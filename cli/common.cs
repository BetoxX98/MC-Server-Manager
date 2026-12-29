// Código de consola compartido por create-server.cs y start-server.cs: lectura de parámetros y
// mensajes. Se incluye con #:include, por lo que solo puede declarar tipos (sin instrucciones de
// nivel superior). La lógica que no depende de la consola vive en shared/.

using McServerManager.Core;
using Spectre.Console;

#region Command line

/// <summary>
/// Lee parámetros del tipo "--opcion valor" y "--flag". Los problemas no lanzan excepciones:
/// se acumulan en Errors para mostrarlos todos juntos antes de hacer nada.
/// </summary>
class CommandLine
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Errors { get; } = [];

    public static CommandLine Parse(string[] args, string[] options, string[] flags)
    {
        var line = new CommandLine();

        for (var i = 0; i < args.Length; i++)
        {
            var argument = args[i];
            var hasValue = i + 1 < args.Length && !args[i + 1].StartsWith("--");

            if (flags.Contains(argument, StringComparer.OrdinalIgnoreCase))
            {
                line._flags.Add(argument);
            }
            else if (options.Contains(argument, StringComparer.OrdinalIgnoreCase))
            {
                if (!hasValue)
                    line.Errors.Add($"{argument} needs a value.");
                else if (!line._values.TryAdd(argument, args[++i]))
                    line.Errors.Add($"{argument} is repeated.");
            }
            else
            {
                line.Errors.Add($"Unknown parameter: {argument}");

                // Se salta su valor para no informar dos veces del mismo error.
                if (argument.StartsWith("--") && hasValue)
                    i++;
            }
        }

        return line;
    }

    public bool Has(string flag) => _flags.Contains(flag);

    public string? Value(string option) => _values.GetValueOrDefault(option);

    public int? Number(string option, int min, int max)
    {
        if (Value(option) is not { } value)
            return null;

        if (int.TryParse(value, out var number) && number >= min && number <= max)
            return number;

        Errors.Add($"{option} must be a number between {min} and {max}.");
        return null;
    }

    public bool? Boolean(string option)
    {
        if (Value(option) is not { } value)
            return null;

        if (bool.TryParse(value, out var result))
            return result;

        Errors.Add($"{option} must be true or false.");
        return null;
    }

    /// <summary>Devuelve el valor tal y como está escrito en la lista de opciones válidas.</summary>
    public string? Choice(string option, IReadOnlyList<string> choices)
    {
        if (Value(option) is not { } value)
            return null;

        var match = choices.FirstOrDefault(choice => choice.Equals(value, StringComparison.OrdinalIgnoreCase));

        if (match is null)
            Errors.Add($"{option} must be one of: {string.Join(", ", choices)}.");

        return match;
    }
}

#endregion

#region Downloads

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
}

#endregion

#region Server selection

/// <summary>El servidor pedido por parámetro, en los scripts que actúan sobre uno ya creado.</summary>
record ServerParameters(string? Version, string? Name, bool Unattended, bool Stop, IReadOnlyList<string> Errors)
{
    /// <param name="args">Los argumentos del script.</param>
    /// <param name="servers">Los servidores entre los que se puede elegir.</param>
    /// <param name="flags">Parámetros sin valor que admite el script, además de --unattended.</param>
    public static ServerParameters Parse(string[] args, IReadOnlyList<ServerEntry> servers, params string[] flags)
    {
        var line = CommandLine.Parse(args, options: ["--version", "--name"], flags: ["--unattended", .. flags]);

        var version = line.Choice("--version", ServerCatalog.Versions(servers));

        // Con una versión válida, el nombre se busca solo dentro de ella.
        var name = line.Choice("--name", ServerCatalog.Names(servers, version));

        if (line.Has("--unattended"))
        {
            if (line.Value("--version") is null)
                line.Errors.Add("--version is required with --unattended.");

            if (line.Value("--name") is null)
                line.Errors.Add("--name is required with --unattended.");
        }

        return new ServerParameters(version, name, line.Has("--unattended"), line.Has("--stop"), line.Errors);
    }
}

#endregion

#region Console UI

static partial class ConsoleUi
{
    private const int ServersPerPage = 15;

    /// <summary>Pregunta lo que no haya llegado por parámetro: primero la versión y luego el servidor.</summary>
    public static (string Version, string Name) ResolveServer(
        ServerParameters parameters, IReadOnlyList<ServerEntry> servers, string action)
    {
        var version = parameters.Version
                      ?? AskFromList("Which [green]Minecraft version[/]?", ServerCatalog.Versions(servers, parameters.Name));
        var name = parameters.Name
                   ?? AskFromList($"Which [green]server[/] do you want to {action}?", ServerCatalog.Names(servers, version));

        return (version, name);
    }

    private static string AskFromList(string title, IReadOnlyList<string> items) =>
        AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title(title)
                .PageSize(ServersPerPage)
                .EnableSearch()
                .UseConverter(item => Markup.Escape(item))
                .AddChoices(items));

    public static void ShowHeader()
    {
        AnsiConsole.Write(new FigletText("MC Server").Color(Color.Green));
        AnsiConsole.Write(new Rule("[grey]MC Server Manager[/]").LeftJustified());
        AnsiConsole.WriteLine();
    }

    public static void ShowWarning(string message) =>
        AnsiConsole.MarkupLineInterpolated($"[yellow]{message}[/]");

    public static void ShowError(string message) =>
        AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] {message}");

    /// <summary>Muestra y registra todos los errores de los parámetros.</summary>
    public static void ShowParameterErrors(IReadOnlyList<string> errors)
    {
        foreach (var error in errors)
        {
            SessionLog.Write(LogLevel.Error, error);
            ShowError(error);
        }
    }
}

#endregion
