namespace McServerManager.Core;

#region Version catalog

public record VersionCatalogFile(IReadOnlyList<MinecraftVersion> Versions, BoreRelease? Bore = null);

// FabricServer es null en las versiones que no lo soportan (anteriores a la 1.14).
public record MinecraftVersion(
    string Minecraft,
    JavaRuntime Java,
    ServerDownload VanillaServer,
    ServerDownload? FabricServer = null);

public record JavaRuntime(int Version, Uri Url);

public record ServerDownload(Uri Url);

#endregion

#region Server

public enum ServerType
{
    Vanilla,
    Fabric
}

/// <summary>El .jar de un servidor: de dónde sale, dónde se cachea y cómo se llama en el servidor.</summary>
public record ServerPackage(ServerType Type, Uri Url, string CachedJar, string JarName)
{
    public static ServerPackage For(AppPaths paths, MinecraftVersion version, ServerType type)
    {
        if (type == ServerType.Vanilla)
            return new(type, version.VanillaServer.Url, paths.CachedServerJar(version), "server.jar");

        var url = version.FabricServer!.Url;

        return new(type, url, paths.CachedFabricJar(version, url), "fabric-server-launch.jar");
    }
}

/// <summary>Ajustes del comando de arranque. Se guardan en start.bat.</summary>
public record LaunchSettings(int RamGb = 2);

/// <summary>Ajustes del juego. Se guardan en server.properties.</summary>
public record GameSettings(
    int MaxPlayers = 20,
    string GameMode = "survival",
    string Difficulty = "easy",
    int Port = 25565,
    bool OnlineMode = true);

public record ServerConfiguration(LaunchSettings Launch, GameSettings Game);

#endregion
