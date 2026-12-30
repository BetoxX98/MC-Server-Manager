namespace McServerManager.Core;

/// <summary>Único punto donde se definen las rutas que se leen o escriben, a partir de una carpeta raíz.</summary>
/// <param name="Root">La carpeta del proyecto: la que contiene versions.json.</param>
/// <param name="ServersFolder">Dónde están los servidores, si no es servers/ dentro de la raíz.</param>
public record AppPaths(string Root, string? ServersFolder = null)
{
    #region Roots

    /// <summary>Raíz para las apps basadas en fichero, buscada desde la carpeta del script.</summary>
    public static AppPaths FromScriptDirectory()
    {
        // En las apps basadas en fichero, AppContext.BaseDirectory apunta a la caché de
        // compilación, no a la carpeta del script.
        var start = AppContext.GetData("EntryPointFileDirectoryPath") as string
                    ?? Directory.GetCurrentDirectory();

        // Sin catálogo se sigue con la carpeta de partida: al leerlo se informa del error.
        return new AppPaths(FindRoot(start) ?? start);
    }

    /// <summary>La primera carpeta con versions.json desde la indicada hacia arriba, o null.</summary>
    public static string? FindRoot(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "versions.json")))
                return directory.FullName;
        }

        return null;
    }

    #endregion

    #region Files and directories

    public string CatalogFile => Path.Combine(Root, "versions.json");

    public string LogsDirectory => Path.Combine(Root, "logs");

    public string ServersDirectory => ServersFolder ?? Path.Combine(Root, "servers");

    // servers/<versión>/<nombre>/: el nombre solo tiene que ser único dentro de su versión.
    public string ServerDirectory(string version, string name) => Path.Combine(ServersDirectory, version, name);

    #endregion

    #region Download cache

    // java/ y jars/ son cachés compartidas entre servidores.
    public string JavaArchive(JavaRuntime java) =>
        Path.Combine(Root, "java", Path.GetFileName(java.Url.LocalPath));

    public string CachedServerJar(MinecraftVersion version) =>
        Path.Combine(JarsDirectory(ServerType.Vanilla, version), "server.jar");

    // La URL acaba en .../<loader>/<installer>/server/jar. Ambas versiones van en el nombre
    // para que al actualizarlas en el JSON no se reutilice un .jar antiguo.
    public string CachedFabricJar(MinecraftVersion version, Uri url)
    {
        var loader = url.Segments[^4].TrimEnd('/');
        var installer = url.Segments[^3].TrimEnd('/');

        return Path.Combine(JarsDirectory(ServerType.Fabric, version), $"fabric-{loader}-{installer}.jar");
    }

    // Los mods se cachean por hash: dos modpacks con el mismo mod lo comparten.
    public string CachedMod(ModpackFile mod) =>
        Path.Combine(Root, "jars", "mods", mod.Hashes.Sha1, Path.GetFileName(mod.Path));

    // Caché de .jar separada por tipo de servidor: jars/<tipo>/<versión>/
    private string JarsDirectory(ServerType type, MinecraftVersion version) =>
        Path.Combine(Root, "jars", type.ToString().ToLowerInvariant(), version.Minecraft);

    #endregion

    #region Installer

    public string AppProject => Path.Combine(Root, "app", "McServerManager.App.csproj");

    public string InstallerScript => Path.Combine(Root, "installer", "McServerManager.iss");

    public string ArtifactsDirectory => Path.Combine(Root, "artifacts");

    public string PublishDirectory => Path.Combine(ArtifactsDirectory, "publish");

    #endregion

    #region Modpacks

    /// <summary>La carpeta de todos los modpacks, con una subcarpeta por versión de Minecraft.</summary>
    public string ModpacksRoot => Path.Combine(Root, "modpacks");

    public string ModpacksDirectory(MinecraftVersion version) => Path.Combine(ModpacksRoot, version.Minecraft);

    public IReadOnlyList<string> Modpacks(MinecraftVersion version)
    {
        var directory = ModpacksDirectory(version);

        return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.mrpack") : [];
    }

    #endregion
}
