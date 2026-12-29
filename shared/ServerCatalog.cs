namespace McServerManager.Core;

public record ServerEntry(string Version, string Name);

/// <summary>Los servidores ya creados.</summary>
public static class ServerCatalog
{
    /// <summary>Servidores de servers/&lt;versión&gt;/&lt;nombre&gt;/ que se pueden arrancar.</summary>
    public static IReadOnlyList<ServerEntry> Find(AppPaths paths)
    {
        if (!Directory.Exists(paths.ServersDirectory))
            return [];

        // Sin start.bat no es un servidor creado por este programa (o quedó a medias).
        return Directory
            .EnumerateDirectories(paths.ServersDirectory)
            .SelectMany(versionDirectory => Directory.EnumerateDirectories(versionDirectory))
            .Where(directory => File.Exists(Path.Combine(directory, ServerLauncher.StartScript)))
            .Select(directory => new ServerEntry(
                Path.GetFileName(Path.GetDirectoryName(directory)!),
                Path.GetFileName(directory)))
            .ToList();
    }

    public static ServerType TypeOf(string serverDirectory) =>
        File.Exists(Path.Combine(serverDirectory, "fabric-server-launch.jar")) ? ServerType.Fabric : ServerType.Vanilla;

    /// <summary>Versiones con servidores, de la más nueva a la más antigua.</summary>
    public static IReadOnlyList<string> Versions(IReadOnlyList<ServerEntry> servers, string? withName = null) =>
        servers
            .Where(server => withName is null || server.Name.Equals(withName, StringComparison.OrdinalIgnoreCase))
            .Select(server => server.Version)
            .Distinct()
            .OrderByDescending(version => System.Version.TryParse(version, out var parsed) ? parsed : new Version())
            .ToList();

    /// <summary>Nombres de los servidores de una versión, o de todas si no se indica.</summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<ServerEntry> servers, string? version) =>
        servers
            .Where(server => version is null || server.Version == version)
            .Select(server => server.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
