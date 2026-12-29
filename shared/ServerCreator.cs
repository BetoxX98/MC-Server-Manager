namespace McServerManager.Core;

/// <summary>Todo lo necesario para crear un servidor, ya preguntado y validado.</summary>
public record NewServer(
    string Name,
    MinecraftVersion Version,
    ServerType Type,
    Modpack? Modpack,
    ServerConfiguration Configuration)
{
    public IReadOnlyList<ModpackFile> Mods => Modpack?.ServerFiles.ToList() ?? [];
}

/// <summary>
/// Los pasos para crear un servidor, en este orden: <see cref="DownloadRuntimeAsync"/>,
/// <see cref="DownloadModsAsync"/> y <see cref="Create"/>. Las descargas van separadas para que
/// cada interfaz muestre su avance por apartados.
/// </summary>
public class ServerCreator(AppPaths paths, Downloader downloader)
{
    #region Downloads

    /// <summary>Descarga Java y el .jar del servidor a la caché compartida (solo lo que falte).</summary>
    /// <param name="server">El servidor que se va a crear.</param>
    /// <param name="track">Da el avance de cada fichero a partir de su nombre para mostrar.</param>
    public async Task DownloadRuntimeAsync(NewServer server, Func<string, IDownloadProgress> track)
    {
        var java = server.Version.Java;
        var package = ServerPackage.For(paths, server.Version, server.Type);
        var javaLabel = string.Format(Strings.JavaLabel, java.Version);
        var serverLabel = $"{server.Type} {server.Version.Minecraft}";

        await downloader.EnsureFileAsync(java.Url, paths.JavaArchive(java), javaLabel, track(javaLabel));
        await downloader.EnsureFileAsync(package.Url, package.CachedJar, serverLabel, track(serverLabel));
    }

    /// <summary>Descarga los mods del modpack; no hace nada si no hay modpack.</summary>
    public async Task DownloadModsAsync(NewServer server, Func<string, IDownloadProgress> track)
    {
        foreach (var mod in server.Mods)
        {
            var label = Path.GetFileName(mod.Path);

            await downloader.EnsureFileAsync(
                mod.Downloads[0], paths.CachedMod(mod), label, track(label), mod.Hashes.Sha1);
        }
    }

    #endregion

    #region Creation

    /// <summary>Crea la carpeta del servidor con lo ya descargado y devuelve su ruta.</summary>
    /// <param name="server">El servidor que se va a crear.</param>
    /// <param name="runJavaExtraction">Ver <see cref="JavaInstaller.EnsureExtracted"/>.</param>
    public string Create(NewServer server, Action<Action>? runJavaExtraction = null)
    {
        var javaExecutable = JavaInstaller.EnsureExtracted(paths.JavaArchive(server.Version.Java), runJavaExtraction);
        var package = ServerPackage.For(paths, server.Version, server.Type);
        var directory = paths.ServerDirectory(server.Version.Minecraft, server.Name);

        // El modpack se aplica primero para que la configuración elegida tenga prioridad.
        if (server.Modpack is not null)
            ModpackInstaller.Install(server.Modpack, directory, paths);

        ServerBuilder.Create(directory, server.Version, package, javaExecutable, server.Configuration);
        return directory;
    }

    #endregion
}
