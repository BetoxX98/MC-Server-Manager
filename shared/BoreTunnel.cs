using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace McServerManager.Core;

/// <summary>Lo que se guarda de una conexión. Sin puerto público, el servidor de Bore asigna uno libre.</summary>
public record TunnelSettings(string Alias, int LocalPort, int? PublicPort = null);

public enum TunnelState
{
    Stopped,
    Connecting,
    Open
}

/// <summary>
/// Una conexión: un proceso "bore local" que dura mientras esté abierta. Los avisos llegan en el
/// contexto desde el que se llamó a <see cref="Start"/> (en la aplicación, el hilo de interfaz).
/// </summary>
public sealed partial class BoreTunnel(TunnelSettings settings)
{
    public const string Server = "bore.pub";

    private Process? _process;

    public event Action? Changed;

    public TunnelSettings Settings { get; } = settings;

    public TunnelState State { get; private set; }

    /// <summary>La dirección que se comparte, mientras está abierta.</summary>
    public string? Address { get; private set; }

    /// <summary>Por qué se cerró sola, o por qué no llegó a abrirse.</summary>
    public string? Error { get; private set; }

    public void Start(string executable)
    {
        if (_process is not null)
            return;

        var start = new ProcessStartInfo(executable)
        {
            ArgumentList = { "local", $"{Settings.LocalPort}", "--to", Server },
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        if (Settings.PublicPort is { } port)
        {
            start.ArgumentList.Add("--port");
            start.ArgumentList.Add($"{port}");
        }

        // Sin colores y con los mensajes informativos, que es donde dice la dirección asignada.
        start.Environment["NO_COLOR"] = "1";
        start.Environment["RUST_LOG"] = "info";

        Error = null;

        try
        {
            _process = Process.Start(start)!;
        }
        catch (Win32Exception ex)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            Error = ex.Message;
            Changed?.Invoke();
            return;
        }

        ChildProcesses.CloseWithThisProcess(_process);
        State = TunnelState.Connecting;
        Changed?.Invoke();
        _ = WatchAsync(_process);
    }

    public void Stop()
    {
        if (_process is not { } process)
            return;

        _process = null;

        try
        {
            process.Kill();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }

        State = TunnelState.Stopped;
        Address = null;
        Changed?.Invoke();
    }

    private async Task WatchAsync(Process process)
    {
        using var _ = process;
        var errors = process.StandardError.ReadToEndAsync();
        string? last = null;

        while (await process.StandardOutput.ReadLineAsync() is { } line)
        {
            var text = AnsiCodes().Replace(line, "");
            SessionLog.Write(LogLevel.Info, $"bore: {text}");
            last = text;

            if (_process == process && Listening().Match(text) is { Success: true } match)
            {
                Address = match.Groups[1].Value;
                State = TunnelState.Open;
                Changed?.Invoke();
            }
        }

        var error = await errors;
        await process.WaitForExitAsync();

        // Detenida por el usuario: no hay nada que contar.
        if (_process != process)
            return;

        if (process.ExitCode != 0)
        {
            SessionLog.Write(LogLevel.Error, $"bore: {error}");
            var first = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            Error = first?.Replace("Error: ", "") ?? last ?? $"exit code {process.ExitCode}";
        }

        _process = null;
        State = TunnelState.Stopped;
        Address = null;
        Changed?.Invoke();
    }

    [GeneratedRegex(@"listening at (\S+:\d+)")]
    private static partial Regex Listening();

    [GeneratedRegex(@"\x1B\[[0-9;]*m")]
    private static partial Regex AnsiCodes();
}
