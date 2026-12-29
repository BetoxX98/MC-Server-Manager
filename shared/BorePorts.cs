namespace McServerManager.Core;

public static class BorePorts
{
    /// <summary>El mínimo que admite el servidor público de Bore.</summary>
    public const int Minimum = 1024;

    public const int Maximum = 65535;

    // Por debajo quedan los puertos de muchos programas; por encima, los que Windows reparte solo.
    private const int RandomFrom = 20000;
    private const int RandomTo = 49151;

    // Dentro del rango, los habituales de juegos y servicios conocidos.
    private static readonly (int From, int To)[] Avoided =
    [
        (22000, 22000), // Syncthing
        (25565, 25576), // Minecraft y RCON
        (27000, 27050), // Steam y MongoDB
        (32400, 32400)  // Plex
    ];

    /// <summary>Un puerto público al azar poco probable de estar ocupado. No garantiza que esté libre.</summary>
    public static int Random()
    {
        int port;

        do
        {
            port = System.Random.Shared.Next(RandomFrom, RandomTo + 1);
        }
        while (Avoided.Any(range => port >= range.From && port <= range.To));

        return port;
    }
}
