#:package Spectre.Console@0.57.2
// Las apps basadas en fichero se publican como AOT por defecto, lo que desactiva
// la deserialización JSON por reflexión.
#:property PublishAot=false
#:include shared/common.cs

using System.ComponentModel;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Spectre.Console;

#region Entry point

// Flujo principal del script. Devuelve 0 si todo va bien (o si el usuario cancela)
// y 1 si hay un error controlado.
try
{
    SessionLog.Write(LogLevel.Info, "Session started.");

    // 1. Cargar el catálogo de versiones.
    var paths = AppPaths.FromScriptDirectory();
    var versions = VersionCatalog.Load(paths.CatalogFile);
    SessionLog.Write(LogLevel.Info, $"Catalog loaded with {versions.Count} versions.");

    // 2. Validar todos los parámetros antes de preguntar, descargar o crear nada.
    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");
    var (parameters, errors) = CreateParameters.Parse(args, versions, paths);

    ConsoleUi.ShowHeader();

    if (errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(errors);
        return 1;
    }

    // 3. Completar lo que no llegue por parámetro: versión, nombre, tipo, modpack y EULA.
    //    Sin EULA no se descarga ni se crea nada.
    // Si ya se ha pedido Fabric, solo se ofrecen las versiones que lo soportan.
    var version = parameters.Version ?? ConsoleUi.AskVersion(
        parameters.Type == ServerType.Fabric
            ? versions.Where(item => item.FabricServer is not null).ToList()
            : versions);

    // Con --name pero sin --version, la repetición solo se puede comprobar ahora.
    if (parameters.Name is { } givenName && ServerName.GetError(givenName, paths, version) is { } nameError)
    {
        ConsoleUi.ShowParameterErrors([$"--name: {nameError}"]);
        return 1;
    }

    var name = parameters.Name ?? ConsoleUi.AskServerName(paths, version);

    var type =parameters.Type ?? (parameters.Unattended
        ? ServerType.Vanilla
        : ConsoleUi.AskServerType(fabricIsAvailable: version.FabricServer is not null));

    var package = type == ServerType.Fabric
        ? ServerPackage.Fabric(paths, version)
        : ServerPackage.Vanilla(paths, version);

    // Los modpacks solo tienen sentido con Fabric.
    var modpack = parameters.Modpack;

    if (modpack is null && type == ServerType.Fabric && !parameters.Unattended
        && ConsoleUi.AskModpack(paths.Modpacks(version)) is { } modpackFile)
    {
        modpack = Modpack.Load(modpackFile);
    }

    SessionLog.Write(LogLevel.Info, $"Server '{name}': {type} {version.Minecraft}, Java {version.Java.Version}.");

    if (!parameters.AcceptEula && !ConsoleUi.AskEula())
    {
        SessionLog.Write(LogLevel.Info, "EULA rejected. Nothing was created.");
        ConsoleUi.ShowWarning("The server cannot run without accepting the EULA. Nothing was created.");
        return 0;
    }

    var configuration = ConsoleUi.ResolveConfiguration(parameters);
    SessionLog.Write(LogLevel.Info, $"Configuration: {configuration}");

    // 4. Preparar Java y el servidor en la caché compartida (solo lo que falte).
    using var http = new HttpClient();
    var downloader = new Downloader(http);
    var javaArchive = paths.JavaArchive(version.Java);

    ConsoleUi.ShowSection("Java and server");

    await ConsoleUi.RunWithProgressAsync(async progress =>
    {
        await downloader.EnsureFileAsync(version.Java.Url, javaArchive, $"Java {version.Java.Version}", progress);
        await downloader.EnsureFileAsync(package.Url, package.CachedJar, $"{type} {version.Minecraft}", progress);
    });

    // Los mods van en su propia sección, solo si hay un modpack.
    var mods = modpack?.ServerFiles.ToList() ?? [];

    if (mods.Count > 0)
    {
        ConsoleUi.ShowSection($"Mods ({mods.Count})");

        await ConsoleUi.RunWithProgressAsync(async progress =>
        {
            foreach (var mod in mods)
            {
                await downloader.EnsureFileAsync(
                    mod.Downloads[0], paths.CachedMod(mod), Path.GetFileName(mod.Path), progress, mod.Hashes.Sha1);
            }
        });
    }

    var javaExecutable = JavaInstaller.EnsureExtracted(javaArchive);

    // 5. Crear la carpeta independiente del servidor.
    var serverDirectory = paths.ServerDirectory(version.Minecraft, name);
    // El modpack se aplica primero para que la configuración elegida tenga prioridad.
    if (modpack is not null)
        ModpackInstaller.Install(modpack, serverDirectory, paths);

    ServerBuilder.Create(serverDirectory, version, package, javaExecutable, configuration);
    ConsoleUi.ShowSuccess(serverDirectory);

    // 6. Arrancar el servidor si el usuario quiere.
    if (parameters.Start ?? (!parameters.Unattended && ConsoleUi.AskStartNow()))
        ServerLauncher.Start(serverDirectory);

    SessionLog.Write(LogLevel.Info, "Session finished successfully.");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                               or TaskCanceledException or JsonException or InvalidDataException
                               or Win32Exception)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}
catch (Exception ex)
{
    // Un error no previsto también debe quedar registrado antes de que el script termine.
    SessionLog.Write(LogLevel.Error, $"Unexpected error: {ex}");
    throw;
}

#endregion

#region Models

record VersionCatalogFile(IReadOnlyList<MinecraftVersion> Versions);

// FabricServer es null en las versiones que no lo soportan (anteriores a la 1.14).
record MinecraftVersion(
    string Minecraft,
    JavaRuntime Java,
    ServerDownload VanillaServer,
    ServerDownload? FabricServer = null);

record JavaRuntime(int Version, Uri Url);

record ServerDownload(Uri Url);

enum ServerType
{
    Vanilla,
    Fabric
}

/// <summary>El .jar de un servidor: de dónde sale, dónde se cachea y cómo se llama en el servidor.</summary>
record ServerPackage(ServerType Type, Uri Url, string CachedJar, string JarName)
{
    public static ServerPackage Vanilla(AppPaths paths, MinecraftVersion version) =>
        new(ServerType.Vanilla, version.VanillaServer.Url, paths.CachedServerJar(version), "server.jar");

    public static ServerPackage Fabric(AppPaths paths, MinecraftVersion version)
    {
        var url = version.FabricServer!.Url;

        return new(ServerType.Fabric, url, paths.CachedFabricJar(version, url), "fabric-server-launch.jar");
    }
}

/// <summary>Ajustes del comando de arranque. Se guardan en start.bat.</summary>
record LaunchSettings(int RamGb = 2);

/// <summary>Ajustes del juego. Se guardan en server.properties.</summary>
record GameSettings(
    int MaxPlayers = 20,
    string GameMode = "survival",
    string Difficulty = "easy",
    int Port = 25565,
    bool OnlineMode = true);

record ServerConfiguration(LaunchSettings Launch, GameSettings Game);

// Contenido de modrinth.index.json, el índice que lleva dentro un .mrpack.
record ModpackIndex(string Name, IReadOnlyList<ModpackFile> Files);

record ModpackFile(string Path, ModpackHashes Hashes, IReadOnlyList<Uri> Downloads, ModpackEnvironment? Env = null);

record ModpackHashes(string Sha1);

record ModpackEnvironment(string Server);

#endregion

#region Parameters

/// <summary>Valores recibidos por parámetro. Un null significa que no se ha indicado.</summary>
record CreateParameters(
    bool Unattended,
    bool AcceptEula,
    string? Name,
    MinecraftVersion? Version,
    ServerType? Type,
    Modpack? Modpack,
    int? RamGb,
    int? MaxPlayers,
    string? GameMode,
    string? Difficulty,
    int? Port,
    bool? OnlineMode,
    bool? Start)
{
    private static readonly string[] Options =
    [
        "--name", "--version", "--type", "--modpack", "--ram", "--max-players",
        "--gamemode", "--difficulty", "--port", "--online-mode", "--start"
    ];

    private static readonly string[] Flags = ["--accept-eula", "--unattended"];

    public bool HasConfiguration =>
        RamGb is not null || MaxPlayers is not null || GameMode is not null
        || Difficulty is not null || Port is not null || OnlineMode is not null;

    public static (CreateParameters Parameters, IReadOnlyList<string> Errors) Parse(
        string[] args, IReadOnlyList<MinecraftVersion> versions, AppPaths paths)
    {
        var line = CommandLine.Parse(args, Options, Flags);

        var version = ParseVersion(line, versions);

        var name = line.Value("--name");

        if (name is not null && ServerName.GetError(name, paths, version) is { } nameError)
            line.Errors.Add($"--name: {nameError}");

        var type = ParseType(line, version);
        var modpack = ParseModpack(line, version, type, paths);

        var parameters = new CreateParameters(
            Unattended: line.Has("--unattended"),
            AcceptEula: line.Has("--accept-eula"),
            Name: name,
            Version: version,
            Type: type,
            Modpack: modpack,
            RamGb: line.Number("--ram", GameOptions.MinRamGb, GameOptions.MaxRamGb),
            MaxPlayers: line.Number("--max-players", GameOptions.MinPlayers, GameOptions.MaxPlayers),
            GameMode: line.Choice("--gamemode", GameOptions.GameModes),
            Difficulty: line.Choice("--difficulty", GameOptions.Difficulties),
            Port: line.Number("--port", GameOptions.MinPort, GameOptions.MaxPort),
            OnlineMode: line.Boolean("--online-mode"),
            Start: line.Boolean("--start"));

        if (parameters.Unattended)
            RequireForUnattended(line);

        return (parameters, line.Errors);
    }

    private static MinecraftVersion? ParseVersion(CommandLine line, IReadOnlyList<MinecraftVersion> versions)
    {
        if (line.Value("--version") is not { } value)
            return null;

        var version = versions.FirstOrDefault(item => item.Minecraft == value);

        if (version is null)
            line.Errors.Add($"--version: '{value}' is not in the catalog.");

        return version;
    }

    private static ServerType? ParseType(CommandLine line, MinecraftVersion? version)
    {
        if (line.Choice("--type", ["vanilla", "fabric"]) is not { } value)
            return null;

        var type = Enum.Parse<ServerType>(value, ignoreCase: true);

        if (type == ServerType.Fabric && version is { FabricServer: null })
            line.Errors.Add($"--type: Fabric is not available for {version.Minecraft}.");

        return type;
    }

    private static Modpack? ParseModpack(
        CommandLine line, MinecraftVersion? version, ServerType? type, AppPaths paths)
    {
        if (line.Value("--modpack") is not { } value)
            return null;

        // Sin versión y tipo no se puede comprobar el modpack antes de empezar.
        if (line.Value("--version") is null || type != ServerType.Fabric)
        {
            line.Errors.Add("--modpack needs --version and --type fabric.");
            return null;
        }

        // La versión no existe: ese error ya está registrado.
        if (version is null)
            return null;

        var file = paths.Modpacks(version).FirstOrDefault(path =>
            Path.GetFileNameWithoutExtension(path).Equals(value, StringComparison.OrdinalIgnoreCase));

        if (file is null)
        {
            line.Errors.Add($"--modpack: '{value}' is not in modpacks/{version.Minecraft}.");
            return null;
        }

        try
        {
            return Modpack.Load(file);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
        {
            line.Errors.Add($"--modpack: {ex.Message}");
            return null;
        }
    }

    private static void RequireForUnattended(CommandLine line)
    {
        if (line.Value("--name") is null)
            line.Errors.Add("--name is required with --unattended.");

        if (line.Value("--version") is null)
            line.Errors.Add("--version is required with --unattended.");

        if (!line.Has("--accept-eula"))
            line.Errors.Add("--accept-eula is required with --unattended.");
    }
}

static class ServerName
{
    // El nombre se usa como carpeta: debe ser válido en Windows y no repetirse en su versión.
    // Sin versión solo se puede comprobar que sea válido.
    public static string? GetError(string name, AppPaths paths, MinecraftVersion? version)
    {
        var isValid = !string.IsNullOrWhiteSpace(name)
                      && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
                      && name == name.Trim()
                      && !name.EndsWith('.');

        if (!isValid)
            return "That is not a valid folder name.";

        return version is not null && Path.Exists(paths.ServerDirectory(version.Minecraft, name))
            ? $"A {version.Minecraft} server with that name already exists."
            : null;
    }
}

#endregion

#region Paths

// Rutas propias de la creación; las comunes están en shared/common.cs.
partial record AppPaths
{
    public string CatalogFile => Path.Combine(Root, "versions.json");

    // java/ y jars/ son cachés compartidas; servers/ contiene un servidor por nombre.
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

    // Caché de .jar separada por tipo de servidor: jars/<tipo>/<versión>/
    private string JarsDirectory(ServerType type, MinecraftVersion version) =>
        Path.Combine(Root, "jars", type.ToString().ToLowerInvariant(), version.Minecraft);

    // Los mods se cachean por hash: dos modpacks con el mismo mod lo comparten.
    public string CachedMod(ModpackFile mod) =>
        Path.Combine(Root, "jars", "mods", mod.Hashes.Sha1, Path.GetFileName(mod.Path));

    public IReadOnlyList<string> Modpacks(MinecraftVersion version)
    {
        var directory = Path.Combine(Root, "modpacks", version.Minecraft);

        return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.mrpack") : [];
    }
}

#endregion

#region Version catalog

static class VersionCatalog
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        // Si al JSON le falta un campo o viene a null, falla al cargar y no a mitad del proceso.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static IReadOnlyList<MinecraftVersion> Load(string file)
    {
        using var stream = File.OpenRead(file);
        var catalog = JsonSerializer.Deserialize<VersionCatalogFile>(stream, Options);

        return catalog is { Versions.Count: > 0 }
            ? catalog.Versions
            : throw new InvalidDataException($"No versions found in '{file}'.");
    }
}

#endregion

#region Downloads

class Downloader(HttpClient http)
{
    private const int BufferSize = 81_920;
    private const string PartialSuffix = ".part";

    /// <summary>Descarga el fichero solo si todavía no existe en disco.</summary>
    public async Task EnsureFileAsync(
        Uri url, string destination, string label, ProgressContext progress, string? expectedSha1 = null)
    {
        var task = progress.AddTask(Markup.Escape(label));

        if (File.Exists(destination))
        {
            SessionLog.Write(LogLevel.Info, $"{label}: already downloaded at '{destination}'.");
            MarkAsCached(task, label);
            return;
        }

        SessionLog.Write(LogLevel.Info, $"{label}: downloading from {url}");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await DownloadAsync(url, destination, task, expectedSha1);
        SessionLog.Write(LogLevel.Info, $"{label}: saved to '{destination}'.");
    }

    private static void MarkAsCached(ProgressTask task, string label)
    {
        task.Description = Markup.Escape($"{label} (already downloaded)");
        task.Value = task.MaxValue;
    }

    private async Task DownloadAsync(Uri url, string destination, ProgressTask task, string? expectedSha1)
    {
        // ResponseHeadersRead evita cargar el fichero entero en memoria antes de escribirlo.
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        // Sin tamaño conocido no se puede calcular el porcentaje.
        if (response.Content.Headers.ContentLength is { } length)
            task.MaxValue = length;
        else
            task.IsIndeterminate = true;

        // Se escribe en un fichero temporal para que una descarga interrumpida
        // nunca se confunda con una ya completada.
        var partialFile = destination + PartialSuffix;

        await using (var source = await response.Content.ReadAsStreamAsync())
        await using (var target = File.Create(partialFile))
        {
            await CopyWithProgressAsync(source, target, task);
        }

        if (expectedSha1 is not null)
            VerifySha1(partialFile, expectedSha1);

        File.Move(partialFile, destination, overwrite: true);
    }

    private static void VerifySha1(string file, string expectedSha1)
    {
        using (var stream = File.OpenRead(file))
        {
            if (Convert.ToHexString(SHA1.HashData(stream)).Equals(expectedSha1, StringComparison.OrdinalIgnoreCase))
                return;
        }

        File.Delete(file);
        throw new InvalidDataException($"Corrupt download: '{file}' does not match its SHA-1.");
    }

    private static async Task CopyWithProgressAsync(Stream source, Stream target, ProgressTask task)
    {
        var buffer = new byte[BufferSize];
        int bytesRead;

        while ((bytesRead = await source.ReadAsync(buffer)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, bytesRead));
            task.Increment(bytesRead);
        }
    }
}

#endregion

#region Java

static class JavaInstaller
{
    /// <summary>Descomprime el runtime una sola vez y devuelve la ruta a java.exe.</summary>
    public static string EnsureExtracted(string archive)
    {
        var directory = Path.ChangeExtension(archive, null);

        if (!Directory.Exists(directory))
            Extract(archive, directory);

        // El zip trae una carpeta raíz cuyo nombre cambia entre versiones, así que se busca.
        return Directory
            .EnumerateFiles(directory, "java.exe", SearchOption.AllDirectories)
            .FirstOrDefault(file => Path.GetFileName(Path.GetDirectoryName(file)) == "bin")
            ?? throw new InvalidDataException($"java.exe not found in '{directory}'.");
    }

    private static void Extract(string archive, string directory)
    {
        SessionLog.Write(LogLevel.Info, $"Extracting '{archive}'.");

        // Igual que en las descargas: solo se renombra al nombre final si termina bien.
        var temporaryDirectory = $"{directory}.{Environment.ProcessId}.tmp";

        AnsiConsole.Status().Start("Extracting Java...", _ =>
            ZipFile.ExtractToDirectory(archive, temporaryDirectory, overwriteFiles: true));

        Directory.Move(temporaryDirectory, directory);
    }
}

#endregion

#region Modpacks

/// <summary>Un .mrpack: un zip con el índice de mods y los ficheros de configuración.</summary>
record Modpack(string Archive, ModpackIndex Index)
{
    private const string IndexEntry = "modrinth.index.json";

    public IEnumerable<ModpackFile> ServerFiles =>
        Index.Files.Where(file => file.Env?.Server != "unsupported");

    public static Modpack Load(string archive)
    {
        using var zip = ZipFile.OpenRead(archive);
        var entry = zip.GetEntry(IndexEntry)
                    ?? throw new InvalidDataException($"'{archive}' has no {IndexEntry}.");

        using var stream = entry.Open();
        var index = JsonSerializer.Deserialize<ModpackIndex>(stream, JsonSerializerOptions.Web)
                    ?? throw new InvalidDataException($"'{archive}' has an empty index.");

        // El índice viene de fuera y sus valores acaban en rutas y descargas: se validan.
        var isValid = index.Files is not null && index.Files.All(file =>
            !string.IsNullOrEmpty(file.Path)
            && file.Hashes?.Sha1 is { Length: 40 } sha1 && sha1.All(char.IsAsciiHexDigit)
            && file.Downloads is [{ Scheme: "https" }, ..]);

        return isValid
            ? new Modpack(archive, index)
            : throw new InvalidDataException($"'{archive}' has an invalid index.");
    }
}

static class ModpackInstaller
{
    // El orden importa: server-overrides pisa lo que venga en overrides.
    private static readonly string[] OverrideFolders = ["overrides/", "server-overrides/"];

    public static void Install(Modpack modpack, string serverDirectory, AppPaths paths)
    {
        Directory.CreateDirectory(serverDirectory);

        CopyMods(modpack, serverDirectory, paths);
        ExtractOverrides(modpack, serverDirectory);

        SessionLog.Write(LogLevel.Info, $"Modpack '{modpack.Archive}' installed.");
    }

    private static void CopyMods(Modpack modpack, string serverDirectory, AppPaths paths)
    {
        foreach (var file in modpack.ServerFiles)
            File.Copy(paths.CachedMod(file), PrepareDestination(serverDirectory, file.Path), overwrite: true);
    }

    private static void ExtractOverrides(Modpack modpack, string serverDirectory)
    {
        using var zip = ZipFile.OpenRead(modpack.Archive);

        foreach (var folder in OverrideFolders)
        {
            var files = zip.Entries.Where(entry =>
                entry.FullName.StartsWith(folder, StringComparison.Ordinal) && !entry.FullName.EndsWith('/'));

            foreach (var entry in files)
            {
                var destination = PrepareDestination(serverDirectory, entry.FullName[folder.Length..]);
                entry.ExtractToFile(destination, overwrite: true);
            }
        }
    }

    // Impide que una ruta del modpack (con "..", por ejemplo) escriba fuera del servidor.
    private static string PrepareDestination(string serverDirectory, string relativePath)
    {
        var root = Path.GetFullPath(serverDirectory) + Path.DirectorySeparatorChar;
        var destination = Path.GetFullPath(Path.Combine(root, relativePath));

        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The modpack contains an unsafe path: '{relativePath}'.");

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        return destination;
    }
}

#endregion

#region Server creation

static class ServerBuilder
{
    // A partir de la 1.14 server.properties usa nombres; antes usaba números.
    private static readonly Version NamedValuesSince = new(1, 14);

    public static void Create(
        string directory,
        MinecraftVersion version,
        ServerPackage package,
        string javaExecutable,
        ServerConfiguration configuration)
    {
        Directory.CreateDirectory(directory);

        File.Copy(package.CachedJar, Path.Combine(directory, package.JarName), overwrite: true);
        WriteEula(directory);
        WriteProperties(directory, version, configuration.Game);
        WriteStartScript(directory, javaExecutable, package.JarName, configuration.Launch);

        if (package.Type == ServerType.Fabric)
            Directory.CreateDirectory(Path.Combine(directory, "mods"));

        SessionLog.Write(LogLevel.Info, $"Server created at '{directory}'.");
    }

    // Solo se llama después de que el usuario haya aceptado el EULA.
    private static void WriteEula(string directory) =>
        File.WriteAllText(Path.Combine(directory, "eula.txt"), "eula=true" + Environment.NewLine);

    private static void WriteProperties(string directory, MinecraftVersion version, GameSettings game)
    {
        var usesNumbers = Version.Parse(version.Minecraft) < NamedValuesSince;

        // El índice dentro de cada lista es el número que esperan las versiones antiguas.
        var gameMode = usesNumbers ? GameOptions.GameModes.IndexOf(game.GameMode).ToString() : game.GameMode;
        var difficulty = usesNumbers ? GameOptions.Difficulties.IndexOf(game.Difficulty).ToString() : game.Difficulty;

        // El servidor completa por su cuenta las propiedades que no aparecen aquí.
        string[] lines =
        [
            $"max-players={game.MaxPlayers}",
            $"gamemode={gameMode}",
            $"difficulty={difficulty}",
            $"server-port={game.Port}",
            $"online-mode={(game.OnlineMode ? "true" : "false")}"
        ];

        File.WriteAllLines(Path.Combine(directory, "server.properties"), lines);
    }

    private static void WriteStartScript(string directory, string javaExecutable, string jarName, LaunchSettings launch)
    {
        // Ruta relativa: la carpeta del proyecto se puede mover sin romper los servidores.
        var java = Path.GetRelativePath(directory, javaExecutable);

        string[] lines =
        [
            "@echo off",
            "cd /d \"%~dp0\"",
            $"\"{java}\" -Xms{launch.RamGb}G -Xmx{launch.RamGb}G -jar {jarName} nogui",
            "pause"
        ];

        File.WriteAllLines(Path.Combine(directory, ServerLauncher.StartScript), lines);
    }
}

#endregion

#region Console UI

static class GameOptions
{
    public static readonly List<string> GameModes = ["survival", "creative", "adventure", "spectator"];
    public static readonly List<string> Difficulties = ["peaceful", "easy", "normal", "hard"];

    // Los mismos límites valen para las preguntas y para los parámetros.
    public const int MinRamGb = 1, MaxRamGb = 64;
    public const int MinPlayers = 1, MaxPlayers = 1000;
    public const int MinPort = 1, MaxPort = 65535;
}

static partial class ConsoleUi
{
    private const int VersionsPerPage = 15;

    public static MinecraftVersion AskVersion(IReadOnlyList<MinecraftVersion> versions)
    {
        var version = AnsiConsole.Prompt(
            new SelectionPrompt<MinecraftVersion>()
                .Title("Which [green]Minecraft version[/] do you want?")
                .PageSize(VersionsPerPage)
                .EnableSearch()
                .MoreChoicesText("[grey](Move up and down to see more versions)[/]")
                .UseConverter(item => item.Minecraft)
                .AddChoices(versions));

        AnsiConsole.MarkupLineInterpolated($"Minecraft version: [green]{version.Minecraft}[/]");
        return version;
    }

    public static ServerType AskServerType(bool fabricIsAvailable)
    {
        if (!fabricIsAvailable)
        {
            ShowWarning("Fabric is not available for this version. A vanilla server will be created.");
            return ServerType.Vanilla;
        }

        var type = AnsiConsole.Prompt(
            new SelectionPrompt<ServerType>()
                .Title("Server type:")
                .AddChoices(ServerType.Vanilla, ServerType.Fabric));

        AnsiConsole.MarkupLineInterpolated($"Server type: [green]{type}[/]");
        return type;
    }

    /// <summary>Devuelve la ruta del modpack elegido, o null si no se quiere ninguno.</summary>
    public static string? AskModpack(IReadOnlyList<string> modpacks)
    {
        if (modpacks.Count == 0)
        {
            ShowWarning("There are no modpacks for this version.");
            return null;
        }

        if (!AnsiConsole.Confirm("Do you want to add a modpack?", defaultValue: false))
            return null;

        var modpack = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("Modpack:")
                .PageSize(VersionsPerPage)
                .UseConverter(file => Markup.Escape(Path.GetFileNameWithoutExtension(file)))
                .AddChoices(modpacks));

        AnsiConsole.MarkupLineInterpolated($"Modpack: [green]{Path.GetFileNameWithoutExtension(modpack)}[/]");
        return modpack;
    }

    public static string AskServerName(AppPaths paths, MinecraftVersion version) =>
        AnsiConsole.Prompt(
            new TextPrompt<string>("Server [green]name[/]:")
                .Validate(name => ServerName.GetError(name, paths, version) is { } error
                    ? ValidationResult.Error($"[red]{error}[/]")
                    : ValidationResult.Success()));

    public static bool AskEula() =>
        AnsiConsole.Confirm(
            "Do you accept the [link]https://aka.ms/MinecraftEULA[/] (Minecraft EULA)?",
            defaultValue: false);

    /// <summary>Combina los parámetros recibidos con lo que haya que preguntar.</summary>
    public static ServerConfiguration ResolveConfiguration(CreateParameters parameters)
    {
        // Si ya llega algún ajuste, se preguntan los que faltan sin consultar antes.
        var askMissing = !parameters.Unattended
                         && (parameters.HasConfiguration
                             || AnsiConsole.Confirm("Do you want to configure the server?", defaultValue: false));

        // Lo que no llegue por parámetro ni se pregunte toma el valor por defecto.
        return new ServerConfiguration(
            ResolveLaunchSettings(parameters, askMissing),
            ResolveGameSettings(parameters, askMissing));
    }

    public static bool AskStartNow() =>
        AnsiConsole.Confirm("Do you want to start the server now?");

    public static Task RunWithProgressAsync(Func<ProgressContext, Task> work) =>
        AnsiConsole.Progress()
            .Columns(
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new PercentageColumn(),
                new DownloadedColumn(),
                new TransferSpeedColumn(),
                new SpinnerColumn())
            .StartAsync(work);

    public static void ShowSuccess(string serverDirectory)
    {
        AnsiConsole.MarkupLine("[green]Server ready:[/]");
        AnsiConsole.MarkupLineInterpolated($"  [grey]{serverDirectory}[/]");
    }

    private static LaunchSettings ResolveLaunchSettings(CreateParameters parameters, bool askMissing)
    {
        if (askMissing)
            ShowSection("Launch settings");

        var defaults = new LaunchSettings();

        return new LaunchSettings(parameters.RamGb ?? (askMissing
            ? AskNumber("RAM in GB:", defaults.RamGb, GameOptions.MinRamGb, GameOptions.MaxRamGb)
            : defaults.RamGb));
    }

    private static GameSettings ResolveGameSettings(CreateParameters parameters, bool askMissing)
    {
        if (askMissing)
            ShowSection("Server properties");

        var defaults = new GameSettings();

        return new GameSettings(
            MaxPlayers: parameters.MaxPlayers ?? (askMissing
                ? AskNumber("Max players:", defaults.MaxPlayers, GameOptions.MinPlayers, GameOptions.MaxPlayers)
                : defaults.MaxPlayers),
            GameMode: parameters.GameMode ?? (askMissing
                ? AskOption("Game mode", GameOptions.GameModes, defaults.GameMode)
                : defaults.GameMode),
            Difficulty: parameters.Difficulty ?? (askMissing
                ? AskOption("Difficulty", GameOptions.Difficulties, defaults.Difficulty)
                : defaults.Difficulty),
            Port: parameters.Port ?? (askMissing
                ? AskNumber("Port:", defaults.Port, GameOptions.MinPort, GameOptions.MaxPort)
                : defaults.Port),
            OnlineMode: parameters.OnlineMode ?? (askMissing
                ? AnsiConsole.Confirm("Online mode (only official accounts can join)?", defaults.OnlineMode)
                : defaults.OnlineMode));
    }

    public static void ShowSection(string title) =>
        AnsiConsole.Write(new Rule($"[grey]{title}[/]").LeftJustified());

    private static int AskNumber(string question, int defaultValue, int min, int max) =>
        AnsiConsole.Prompt(
            new TextPrompt<int>(question)
                .DefaultValue(defaultValue)
                .Validate(value => value >= min && value <= max
                    ? ValidationResult.Success()
                    : ValidationResult.Error($"[red]Enter a number between {min} and {max}.[/]")));

    private static string AskOption(string title, IReadOnlyList<string> options, string defaultValue)
    {
        var selected = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"{title}:")
                // La opción por defecto va primera para que aparezca ya marcada.
                .AddChoices(options.OrderBy(option => option != defaultValue)));

        AnsiConsole.MarkupLineInterpolated($"{title}: [green]{selected}[/]");
        return selected;
    }
}

#endregion
