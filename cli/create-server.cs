#:package Spectre.Console@0.57.2
// Las apps basadas en fichero se publican como AOT por defecto, lo que desactiva
// la deserialización JSON por reflexión.
#:property PublishAot=false
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Globalization;
using System.ComponentModel;
using System.Text.Json;
using McServerManager.Core;
using Spectre.Console;

#region Entry point

// Flujo principal del script. Devuelve 0 si todo va bien (o si el usuario cancela)
// y 1 si hay un error controlado.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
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
    var server = new NewServer(name, version, type, modpack, configuration);
    using var http = new HttpClient();
    var creator = new ServerCreator(paths, new Downloader(http));

    ConsoleUi.ShowSection("Java and server");

    await ConsoleUi.RunWithProgressAsync(progress =>
        creator.DownloadRuntimeAsync(server, label => new TaskProgress(progress, label)));

    // Los mods van en su propia sección, solo si hay un modpack.
    if (server.Mods.Count > 0)
    {
        ConsoleUi.ShowSection($"Mods ({server.Mods.Count})");

        await ConsoleUi.RunWithProgressAsync(progress =>
            creator.DownloadModsAsync(server, label => new TaskProgress(progress, label)));
    }

    // 5. Crear la carpeta independiente del servidor.
    var serverDirectory = creator.Create(server, ConsoleUi.RunJavaExtraction);
    ConsoleUi.ShowSuccess(serverDirectory);

    // 6. Arrancar el servidor si el usuario quiere.
    if (parameters.Start ?? (!parameters.Unattended && ConsoleUi.AskStartNow()))
    {
        // Solo puede haber uno encendido.
        if (ServerControl.FindRunning(paths) is { } running)
            ConsoleUi.ShowWarning($"{running.Name} ({running.Version}) is already running, so the new server was not started.");
        else
            ServerLauncher.Start(serverDirectory);
    }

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

#endregion

#region Console UI

/// <summary>Muestra el avance de una descarga como una barra de Spectre.</summary>
class TaskProgress(ProgressContext progress, string label) : IDownloadProgress
{
    private readonly ProgressTask _task = progress.AddTask(Markup.Escape(label));

    public void AlreadyDownloaded()
    {
        _task.Description = Markup.Escape($"{label} (already downloaded)");
        _task.Value = _task.MaxValue;
    }

    public void Started(long? totalBytes)
    {
        // Sin tamaño conocido no se puede calcular el porcentaje.
        if (totalBytes is { } length)
            _task.MaxValue = length;
        else
            _task.IsIndeterminate = true;
    }

    public void Advanced(int bytes) => _task.Increment(bytes);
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

    public static void RunJavaExtraction(Action extract) =>
        AnsiConsole.Status().Start("Extracting Java...", _ => extract());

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
