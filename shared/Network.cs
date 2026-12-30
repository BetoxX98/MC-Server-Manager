using System.Net;
using System.Net.NetworkInformation;

namespace McServerManager.Core;

public static class Network
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    /// <summary>La dirección con la que entran los demás desde internet, con el puerto abierto en el router.</summary>
    /// <exception cref="HttpRequestException">No se ha podido averiguar la IP pública.</exception>
    public static async Task<string> PublicAddressAsync(int port)
    {
        try
        {
            var text = await Http.GetStringAsync("https://api.ipify.org").ConfigureAwait(false);

            if (IPAddress.TryParse(text.Trim(), out var address))
                return $"{address}:{port}";
        }
        catch (TaskCanceledException ex)
        {
            throw new HttpRequestException(ex.Message, ex);
        }

        throw new HttpRequestException(Strings.CouldNotGetAddress);
    }

    public static bool IsPortInUse(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port);
}
