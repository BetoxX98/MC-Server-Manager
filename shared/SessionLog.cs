using System.Text;

namespace McServerManager.Core;

public enum LogLevel
{
    Info,
    Error
}

/// <summary>Log de la sesión actual: un fichero distinto por cada ejecución.</summary>
public static class SessionLog
{
    private static readonly Lock Sync = new();
    private static StreamWriter? _writer;

    /// <summary>Carpeta de los logs. Si no se indica, logs/ junto al script que se ejecuta.</summary>
    public static string? Directory { get; set; }

    /// <summary>Se lanza si no se puede escribir en el log, para que cada interfaz lo muestre a su manera.</summary>
    public static event Action<string>? WriteFailed;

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
            WriteFailed?.Invoke(string.Format(Strings.LogWriteFailed, ex.Message));
        }
    }

    private static StreamWriter CreateWriter()
    {
        var directory = Directory ?? AppPaths.FromScriptDirectory().LogsDirectory;
        System.IO.Directory.CreateDirectory(directory);

        // El id de proceso evita colisiones entre instancias lanzadas en el mismo instante.
        var fileName = $"session_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_{Environment.ProcessId}.log";
        var stream = new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew, FileAccess.Write, FileShare.Read);

        // AutoFlush: cada línea llega a disco aunque el proceso termine de forma abrupta.
        return new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
    }
}
