using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Hinkelstein.Core.Foundation.Networking;

internal static class LocalNetwork
{
    public static IReadOnlyList<UnicastIPAddressInformation> Interfaces =>
        [.. NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up && network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .OrderByDescending(network => network.GetIPProperties().GatewayAddresses.Count)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)];

    public static IReadOnlyList<string> Addresses => [.. Interfaces.Select(network => network.Address.ToString())];

    public static IReadOnlyList<IPAddress> BroadcastAddresses =>
        [.. Interfaces.Select(network => BroadcastOf(network.Address, network.IPv4Mask)).Distinct()];

    private static IPAddress BroadcastOf(IPAddress address, IPAddress mask) =>
        new([.. address.GetAddressBytes().Zip(mask.GetAddressBytes(), (part, network) => (byte)(part | ~network))]);
}
