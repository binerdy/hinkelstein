using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Sharing;

public sealed class SharingDesk
{
    private readonly VaultSession session;

    internal SharingDesk(VaultSession session) => this.session = session;

    public IReadOnlyList<Member> MembersOf(string database) => this.session.FindDatabase(database)?.Members.Current ?? [];

    public void Share(string database, string device, Confirmation confirmation)
    {
        var shared = this.RequireMine(database);
        var friend = this.session.Keyring.Devices.First(known => known.Certificate.Device == device && !known.IsRemoved);
        if (friend.Certificate.Person == this.session.Person.Id)
        {
            throw new InvalidOperationException("Your own devices do not need an invitation.");
        }

        confirmation.Use();
        shared.Members.Admit(friend.Certificate, friend.Name);
        this.session.InviteMembers(shared);
    }

    public void StopSharing(string database, string device, Confirmation confirmation)
    {
        var shared = this.RequireMine(database);
        var person = shared.Members.Current.First(member => member.Device == device).Person;
        confirmation.Use();
        shared.Members.Dismiss(device);
        if (shared.Members.Current.All(member => member.Person != person))
        {
            this.session.Vault.DeleteInvitation(database, person);
        }

        this.session.RotateKeys(shared);
    }

    // Someone who was removed may have kept a copy; an entry leaves this list once its password has changed.
    public IReadOnlyList<Entry> PasswordsToChange(string database)
    {
        if (this.session.FindDatabase(database) is not { } shared || shared.Members.LastDismissal is not { } dismissal)
        {
            return [];
        }

        return [.. shared.Entries.Where(entry =>
            entry.Password.Length > 0 && shared.HistoryOf(entry.Id).First(edit => edit.Field == "password").At <= dismissal)];
    }

    internal void AcceptInvitations()
    {
        foreach (var invitation in this.session.Vault.Invitations().Where(this.IsForMe))
        {
            var keys = invitation.OpenKeys(this.session.Person);
            if (keys.Keys.Any(key => !this.session.Keyring.HasKey(invitation.Database, key)))
            {
                using var chain = Foundation.Records.KeyChain.From(keys);
                this.session.Keyring.StoreDatabase(invitation.Database, invitation.Owner.Person, chain);
                this.session.FindDatabase(invitation.Database)?.Records.Keys.Add(keys);
            }

            this.session.Vault.DeleteInvitation(invitation.Database, invitation.Recipient);
        }
    }

    private bool IsForMe(Invitation invitation)
    {
        var knownOwner = this.session.Keyring.OwnerOf(invitation.Database);
        return invitation.Recipient == this.session.Person.Id
            && invitation.IsValid
            && (knownOwner is null || knownOwner == invitation.Owner.Person)
            && this.session.Keyring.Devices.Any(device => !device.IsRemoved && device.Certificate.Person == invitation.Owner.Person);
    }

    private Database RequireMine(string database) =>
        this.session.FindDatabase(database) is { IsMine: true } mine
            ? mine
            : throw new InvalidOperationException("Only the owner decides who may see a database.");
}
