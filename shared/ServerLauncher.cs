using System.Diagnostics;

namespace McServerManager.Core;

public static class ServerLauncher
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

        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerStarted, directory));
    }
}
