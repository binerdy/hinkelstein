using System.Text.Json;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing;

// Tells a removed device to delete its copy. It gets nothing else, and whatever it wants to deliver is ignored.
internal sealed class FarewellConversation(Vault vault, DismissedDevice peer, SecureChannel channel, string appVersion)
{
    // False if the device refuses, has removed this one too, or its version does not know farewells yet.
    public async Task<bool> RunAsync(CancellationToken cancellation)
    {
        var greeting = new SyncGreeting(appVersion, vault.Device.Name, [], [], null, peer.Farewell);
        await channel.SendAsync(JsonSerializer.SerializeToUtf8Bytes(greeting, SyncJson.Default.SyncGreeting), cancellation).ConfigureAwait(false);
        var answer = JsonSerializer.Deserialize(await channel.ReceiveAsync(cancellation).ConfigureAwait(false), SyncJson.Default.SyncGreeting);
        return answer is { Farewell: null }
            && JsonSerializer.Deserialize(await channel.ReceiveAsync(cancellation).ConfigureAwait(false), SyncJson.Default.SyncMessage) is SyncMessage.Erased;
    }
}
