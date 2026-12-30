using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Foundation.Storage;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing;

// Brings two linked devices to the same state. Everything sent stays encrypted, so both vaults may be locked.
internal sealed class SyncConversation(Vault vault, Link peer, SecureChannel channel, string appVersion)
{
    private const int FilePartSize = 2 * 1024 * 1024;

    private bool IsMyDevice => peer.Person == vault.Device.Identity.Person;

    public async Task<SyncResult> RunAsync(CancellationToken cancellation)
    {
        await channel.SendAsync(JsonSerializer.SerializeToUtf8Bytes(this.Greet(), SyncJson.Default.SyncGreeting), cancellation).ConfigureAwait(false);
        var greeting = JsonSerializer.Deserialize(await channel.ReceiveAsync(cancellation).ConfigureAwait(false), SyncJson.Default.SyncGreeting)
            ?? throw new InvalidDataException("The other device did not say hello.");
        if (greeting.Farewell is { } farewell)
        {
            await this.ObeyAsync(farewell, cancellation).ConfigureAwait(false);
            return new SyncResult(greeting.AppVersion, greeting.DeviceName, HasNews: false);
        }

        var hasNews = this.Welcome(greeting);

        // Both directions at once; taking turns would block as soon as both have much to say.
        var sending = this.SendMissingAsync(greeting, cancellation);
        var receiving = this.ReceiveAsync(cancellation);
        await Task.WhenAll(sending, receiving).ConfigureAwait(false);
        return new SyncResult(greeting.AppVersion, greeting.DeviceName, hasNews || await receiving.ConfigureAwait(false));
    }

    private async Task ObeyAsync(Farewell farewell, CancellationToken cancellation)
    {
        if (!this.IsMyDevice || !vault.MustObey(farewell))
        {
            throw new InvalidDataException("This farewell is not meant for this device or outdated.");
        }

        vault.Erase();
        try
        {
            await this.SendAsync(new SyncMessage.Erased(), cancellation).ConfigureAwait(false);
        }
        finally
        {
            vault.NoteErased();
        }
    }

    private SyncGreeting Greet() =>
        new(
            appVersion,
            vault.Device.Name,
            [.. this.DatabasesToSend().Select(vault.FilesOf).Select(files => new DatabaseInventory(files.Id, files.Lengths, files.KnownFiles, files.Gaps))],
            [.. vault.Invitations().Where(invitation => invitation.Recipient == peer.Person)],
            this.IsMyDevice ? vault.Lock : null);

    private IEnumerable<string> DatabasesToSend() =>
        peer.Databases.Where(id => id == vault.Id || (vault.HasDatabase(id) && !vault.Device.Declined.Contains(id)));

    private bool Welcome(SyncGreeting greeting)
    {
        var before = vault.Lock.Version;
        if (this.IsMyDevice && greeting.VaultLock is { } vaultLock)
        {
            vault.ReceiveLock(vaultLock);
        }

        var invitations = greeting.Invitations.Where(invitation =>
            invitation.Recipient == vault.Device.Identity.Person && this.MayInviteTo(invitation.Database) && invitation.Owner?.Person == peer.Person && invitation.IsValid).ToList();
        foreach (var invitation in invitations)
        {
            vault.SaveInvitation(invitation);
        }

        return invitations.Count > 0 || vault.Lock.Version != before;
    }

    private bool MayInviteTo(string database) =>
        Passwords.Database.IsId(database)
        && database != vault.Id
        && (vault.Device.OwnerOf(database) ?? peer.Person) == peer.Person;

    private bool Accepts(string database) =>
        Passwords.Database.IsId(database)
        && !vault.Device.Declined.Contains(database)
        && (this.IsMyDevice
            || peer.Databases.Contains(database)
            || vault.Invitations().Any(invitation => invitation.Database == database && invitation.Owner.Person == peer.Person));

    private async Task SendMissingAsync(SyncGreeting greeting, CancellationToken cancellation)
    {
        var theirs = greeting.Databases.ToDictionary(inventory => inventory.Database);
        foreach (var files in this.DatabasesToSend().Select(vault.FilesOf).ToList())
        {
            var known = theirs.GetValueOrDefault(files.Id);
            foreach (var author in files.Lengths.Keys)
            {
                if (files.ChangesAfter(author, known?.Logs.GetValueOrDefault(author) ?? 0) is var (head, changes))
                {
                    await this.SendAsync(new SyncMessage.LogPart(files.Id, head, changes), cancellation).ConfigureAwait(false);
                }
            }

            foreach (var (author, places) in known?.Gaps ?? new Dictionary<string, IReadOnlyList<int>>())
            {
                var bodies = files.BodiesAt(author, places);
                if (bodies.Count > 0)
                {
                    await this.SendAsync(new SyncMessage.MissingBodies(files.Id, author, bodies), cancellation).ConfigureAwait(false);
                }
            }

            foreach (var name in files.Files.Except(known?.Files ?? []))
            {
                await this.SendFileAsync(files, name, cancellation).ConfigureAwait(false);
            }
        }

        await this.SendAsync(new SyncMessage.Finished(), cancellation).ConfigureAwait(false);
    }

    private async Task SendFileAsync(SealedDatabase files, string name, CancellationToken cancellation)
    {
        var parts = files.ReadFile(name).Chunk(FilePartSize).ToList();
        for (var index = 0; index < parts.Count; index++)
        {
            await this.SendAsync(new SyncMessage.FilePart(files.Id, name, parts[index], index == parts.Count - 1), cancellation).ConfigureAwait(false);
        }
    }

    private Task SendAsync(SyncMessage message, CancellationToken cancellation) =>
        channel.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, SyncJson.Default.SyncMessage), cancellation);

    private async Task<bool> ReceiveAsync(CancellationToken cancellation)
    {
        var hasNews = false;
        using var incoming = new MemoryStream();
        while (true)
        {
            var frame = await channel.ReceiveAsync(cancellation).ConfigureAwait(false);
            switch (JsonSerializer.Deserialize(frame, SyncJson.Default.SyncMessage))
            {
                case SyncMessage.LogPart part when this.Accepts(part.Database):
                    hasNews |= vault.FilesOf(part.Database).TryAppend(part.Head, part.Changes);
                    break;
                case SyncMessage.MissingBodies missing when this.Accepts(missing.Database):
                    hasNews |= vault.FilesOf(missing.Database).TryFill(missing.Device, missing.Bodies);
                    break;
                case SyncMessage.FilePart part:
                    hasNews |= this.Collect(part, incoming);
                    break;
                case SyncMessage.Finished:
                    return hasNews;
                default:
                    break;
            }
        }
    }

    private bool Collect(SyncMessage.FilePart part, MemoryStream incoming)
    {
        if (incoming.Length + part.Content.Length > Passwords.Database.LargestAttachment + FilePartSize)
        {
            throw new InvalidDataException("The other device sent a file that is too large.");
        }

        incoming.Write(part.Content.Span);
        if (!part.IsLast)
        {
            return false;
        }

        var content = incoming.ToArray();
        incoming.SetLength(0);
        var isWanted = this.Accepts(part.Database)
            && Convert.ToHexString(SHA256.HashData(content)) == part.Name
            && vault.FilesOf(part.Database).Wants(part.Name);
        if (isWanted)
        {
            vault.FilesOf(part.Database).WriteFile(part.Name, content);
        }

        return isWanted;
    }
}
