namespace McServerManager.Core;

/// <summary>La imagen que el servidor muestra en la lista de multijugador: un PNG de 64×64 en su carpeta.</summary>
public static class ServerIcon
{
    public const int Size = 64;

    public const string FileName = "server-icon.png";

    // El icono de la aplicación, incluido en la librería.
    private const string DefaultResource = "McServerManager.Core.server-icon.png";

    // Los servidores anteriores no la tienen.
    private static readonly Version FirstSupported = new(1, 7);

    public static bool IsSupported(string minecraftVersion) =>
        Version.TryParse(minecraftVersion, out var version) && version >= FirstSupported;

    /// <summary>El PNG actual, o null si no tiene.</summary>
    public static byte[]? Read(string serverDirectory)
    {
        var file = Path.Combine(serverDirectory, FileName);
        return File.Exists(file) ? File.ReadAllBytes(file) : null;
    }

    /// <summary>Pone la imagen por defecto, salvo que ya haya una (por ejemplo, la de un modpack).</summary>
    public static void WriteDefault(string serverDirectory)
    {
        var file = Path.Combine(serverDirectory, FileName);

        if (File.Exists(file))
            return;

        using var source = typeof(ServerIcon).Assembly.GetManifestResourceStream(DefaultResource)!;
        using var target = File.Create(file);
        source.CopyTo(target);
    }
}
