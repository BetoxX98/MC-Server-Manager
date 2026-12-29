using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace McServerManager.Core;

public enum ServerState
{
    Starting,
    Running,
    Stopping,
    Stopped
}

/// <summary>
/// Un servidor lanzado por este proceso, con su consola redirigida: se leen sus líneas y se le
/// envían comandos. Para abrirlo en una ventana aparte está <see cref="ServerLauncher"/>.
/// Los eventos llegan desde hilos secundarios.
/// </summary>
public sealed partial class ServerProcess
{
    private const string StopCommand = "stop";

    private readonly Process _process;
    private readonly Lock _sync = new();
    private readonly SortedSet<string> _players = new(StringComparer.OrdinalIgnoreCase);
    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ServerProcess(string directory)
    {
        var (java, arguments) = ReadStartScript(directory);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        _process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = java,
                Arguments = arguments,
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = encoding,
                StandardOutputEncoding = encoding,
                StandardErrorEncoding = encoding
            }
        };

        _process.OutputDataReceived += (_, e) => Receive(e.Data);
        _process.ErrorDataReceived += (_, e) => Receive(e.Data);
        Directory = directory;
    }

    public event Action<string>? OutputReceived;

    /// <summary>Ha cambiado el estado o la lista de jugadores.</summary>
    public event Action? Changed;

    public string Directory { get; }

    /// <summary>Se completa cuando el proceso del servidor ha terminado.</summary>
    public Task Exited => _exited.Task;

    public ServerState State { get; private set; } = ServerState.Starting;

    public IReadOnlyList<string> Players
    {
        get
        {
            lock (_sync)
                return [.. _players];
        }
    }

    /// <summary>Lanza el servidor. Hay que suscribirse antes a los eventos.</summary>
    public void Start()
    {
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerStarted, Directory));

        _ = WatchExitAsync();
    }

    /// <summary>Pide al servidor que guarde y se cierre.</summary>
    public void Stop() => Send(StopCommand);

    public void Send(string command)
    {
        if (State == ServerState.Stopped)
            return;

        if (command.Trim().Equals(StopCommand, StringComparison.OrdinalIgnoreCase))
            MarkStopping();

        try
        {
            _process.StandardInput.WriteLine(command);
            _process.StandardInput.Flush();
        }
        catch (IOException ex)
        {
            // El servidor puede haber terminado justo ahora.
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }
    }

    // Desde que se pide parar hasta que el proceso termina, mientras guarda el mundo.
    private void MarkStopping()
    {
        if (State is ServerState.Stopping or ServerState.Stopped)
            return;

        State = ServerState.Stopping;
        Changed?.Invoke();
    }

    private async Task WatchExitAsync()
    {
        // Espera también a que se hayan leído las dos salidas.
        await _process.WaitForExitAsync().ConfigureAwait(false);
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerExited, Directory, _process.ExitCode));

        lock (_sync)
            _players.Clear();

        State = ServerState.Stopped;
        Changed?.Invoke();
        _exited.TrySetResult();
    }

    private void Receive(string? line)
    {
        if (line is null)
            return;

        OutputReceived?.Invoke(line);

        var changed = false;

        // También puede pararlo un operador desde dentro del juego.
        if (StoppingLine().IsMatch(line))
            MarkStopping();

        if (State == ServerState.Starting && ReadyLine().IsMatch(line))
        {
            State = ServerState.Running;
            changed = true;
        }

        lock (_sync)
        {
            if (JoinLine().Match(line) is { Success: true } join)
                changed |= _players.Add(join.Groups["name"].Value);
            else if (LeaveLine().Match(line) is { Success: true } leave)
                changed |= _players.Remove(leave.Groups["name"].Value);
        }

        if (changed)
            Changed?.Invoke();
    }

    // La línea de start.bat: "ruta\java.exe" argumentos
    private static (string Java, string Arguments) ReadStartScript(string directory)
    {
        var script = Path.Combine(directory, ServerLauncher.StartScript);

        foreach (var line in File.ReadLines(script))
        {
            if (JavaCommand().Match(line) is { Success: true } command)
                return (Path.GetFullPath(command.Groups["java"].Value, directory), command.Groups["arguments"].Value);
        }

        throw new InvalidDataException(string.Format(Strings.NoJavaCommand, script));
    }

    [GeneratedRegex("""^"(?<java>[^"]*java(?:\.exe)?)"\s+(?<arguments>.+)$""", RegexOptions.IgnoreCase)]
    private static partial Regex JavaCommand();

    [GeneratedRegex(@"INFO\]:? Done \(")]
    private static partial Regex ReadyLine();

    [GeneratedRegex(@"INFO\]:? Stopping (the )?server$")]
    private static partial Regex StoppingLine();

    // El nombre va justo detrás del nivel, así que un mensaje de chat no se confunde con un aviso.
    [GeneratedRegex(@"INFO\]:? (?<name>\w{1,16})(?: joined the game$|\[/[^\]]*\] logged in )")]
    private static partial Regex JoinLine();

    [GeneratedRegex(@"INFO\]:? (?<name>\w{1,16}) (?:left the game$|lost connection:)")]
    private static partial Regex LeaveLine();
}
