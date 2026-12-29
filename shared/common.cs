// Código compartido por create-server.cs y start-server.cs. Se incluye con #:include,
// por lo que solo puede declarar tipos (sin instrucciones de nivel superior).

using System.Diagnostics;
using System.Text;
using Spectre.Console;

#region Paths

/// <summary>
/// Único punto donde se definen las rutas que leen o escriben los scripts.
/// Cada script puede añadir las suyas en otra parte de este record.
/// </summary>
partial record AppPaths(string Root)
{
    public string LogsDirectory => Path.Combine(Root, "logs");

    public string ServersDirectory => Path.Combine(Root, "servers");

    public static AppPaths FromScriptDirectory()
    {
        // En las apps basadas en fichero, AppContext.BaseDirectory apunta a la caché de
        // compilación, no a la carpeta del script.
        var root = AppContext.GetData("EntryPointFileDirectoryPath") as string
                   ?? Directory.GetCurrentDirectory();

        return new AppPaths(root);
    }

    // servers/<versión>/<nombre>/: el nombre solo tiene que ser único dentro de su versión.
    public string ServerDirectory(string version, string name) => Path.Combine(ServersDirectory, version, name);
}

#endregion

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

#region Logging

enum LogLevel
{
    Info,
    Error
}

/// <summary>Log de la sesión actual: un fichero distinto por cada ejecución de un script.</summary>
static class SessionLog
{
    private static readonly Lock Sync = new();
    private static StreamWriter? _writer;

    /// <summary>Añade una línea al log, creando el fichero en la primera llamada.</summary>
    public static void Write(LogLevel level, string message)
    {
        try
        {
            lock (Sync)
            {
                _writer ??= CreateWriter();
                _writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level.ToString().ToUpperInvariant()}] {message}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Un fallo al loguear no debe interrumpir la ejecución ni ocultar el error original.
            Console.Error.WriteLine($"Could not write to the log: {ex.Message}");
        }
    }

    private static StreamWriter CreateWriter()
    {
        var directory = AppPaths.FromScriptDirectory().LogsDirectory;
        Directory.CreateDirectory(directory);

        // El id de proceso evita colisiones entre instancias lanzadas en el mismo instante.
        var fileName = $"session_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_{Environment.ProcessId}.log";
        var stream = new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew, FileAccess.Write, FileShare.Read);

        // AutoFlush: cada línea llega a disco aunque el proceso termine de forma abrupta.
        return new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
    }
}

#endregion

#region Server launch

static class ServerLauncher
{
    public const string StartScript = "start.bat";

    /// <summary>Arranca el servidor en una ventana nueva, donde se pueden escribir sus comandos.</summary>
    public static void Start(string directory)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(directory, StartScript),
            WorkingDirectory = directory,
            UseShellExecute = true
        });

        SessionLog.Write(LogLevel.Info, $"Server started from '{directory}'.");
    }
}

#endregion

#region Console UI

static partial class ConsoleUi
{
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
