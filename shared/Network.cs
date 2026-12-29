using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace McServerManager.Core;

public static class Network
{
    /// <summary>La dirección con la que entran los demás desde la red local.</summary>
    public static string LocalAddress(int port)
    {
        var address = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up)
            .Select(network => network.GetIPProperties())
            // Con puerta de enlace: descarta los adaptadores virtuales que no salen de este equipo.
            .Where(properties => properties.GatewayAddresses.Count > 0)
            .SelectMany(properties => properties.UnicastAddresses)
            .FirstOrDefault(unicast => unicast.Address.AddressFamily == AddressFamily.InterNetwork);

        return $"{address?.Address.ToString() ?? "localhost"}:{port}";
    }

    public static bool IsPortInUse(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port);
}
