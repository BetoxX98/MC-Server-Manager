using System.ComponentModel;

namespace McServerManager.Core;

/// <summary>
/// Saber si un servidor está encendido, pararlo y borrarlo, lo haya abierto quien lo haya abierto:
/// la aplicación, los scripts o su start.bat.
/// </summary>
public static class ServerControl
{
    // Al parar, el servidor guarda el mundo: en uno grande tarda.
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(90);

    public static bool IsRunning(string serverDirectory) => JavaProcesses(serverDirectory).Count > 0;

    /// <summary>El primer servidor encendido, o null si no hay ninguno.</summary>
    public static ServerEntry? FindRunning(AppPaths paths) => ServerCatalog.Find(paths)
        .FirstOrDefault(server => IsRunning(paths.ServerDirectory(server.Version, server.Name)));

    /// <summary>
    /// Envía stop y espera a que termine. A los de la aplicación se lo pide a ella; a los demás, lo
    /// teclea en su ventana.
    /// </summary>
    /// <exception cref="IOException">No se ha podido parar.</exception>
    public static async Task StopAsync(string serverDirectory)
    {
        var processes = JavaProcesses(serverDirectory);

        if (processes.Count == 0)
            return;

        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogStopRequested, serverDirectory));

        if (!await AppChannel.RequestStopAsync(serverDirectory).ConfigureAwait(false))
        {
            try
            {
                foreach (var process in processes)
                    ProcessInterop.TypeLine(process, "stop");
            }
            catch (Win32Exception ex)
            {
                throw new IOException(string.Format(Strings.CouldNotStop, ex.Message), ex);
            }
        }

        var deadline = DateTime.UtcNow + StopTimeout;

        while (IsRunning(serverDirectory))
        {
            if (DateTime.UtcNow > deadline)
                throw new IOException(string.Format(Strings.CouldNotStop, Strings.StopTimedOut));

            await Task.Delay(500).ConfigureAwait(false);
        }
    }

    /// <summary>Borra el servidor con su mundo. Encendido no se borra.</summary>
    public static void Delete(string serverDirectory)
    {
        if (IsRunning(serverDirectory))
            throw new IOException(Strings.ServerIsRunning);

        Directory.Delete(serverDirectory, recursive: true);
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerDeleted, serverDirectory));
    }

    // Java mantiene abierto el .jar con el que se arrancó, y después el bloqueo del mundo.
    private static IReadOnlyList<int> JavaProcesses(string serverDirectory)
    {
        var world = ServerProperties.Read(serverDirectory).GetValueOrDefault("level-name") is { Length: > 0 } name
            ? name
            : "world";

        string[] files =
        [
            Path.Combine(serverDirectory, "server.jar"),
            Path.Combine(serverDirectory, "fabric-server-launch.jar"),
            Path.Combine(serverDirectory, world, "session.lock")
        ];

        return ProcessInterop.JavaProcessesUsing(files.Where(File.Exists).Select(Path.GetFullPath).ToArray());
    }
}
