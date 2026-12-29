using System.IO.Pipes;

namespace McServerManager.Core;

/// <summary>
/// El canal local por el que se le pide a la aplicación que pare un servidor suyo: solo ella puede
/// escribirle. Es una tubería con nombre del usuario actual; no abre ningún puerto.
/// </summary>
public static class AppChannel
{
    private const string PipeName = "McServerManager.Control";
    private const string Accepted = "ok";

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>True si la aplicación está abierta, el servidor es suyo y le ha enviado stop.</summary>
    public static async Task<bool> RequestStopAsync(string serverDirectory)
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(
                ".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync((int)ConnectTimeout.TotalMilliseconds).ConfigureAwait(false);

            await using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, leaveOpen: true);

            await writer.WriteLineAsync(Path.GetFullPath(serverDirectory)).ConfigureAwait(false);
            return await reader.ReadLineAsync().ConfigureAwait(false) == Accepted;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // La aplicación no está abierta.
            return false;
        }
    }

    /// <summary>Atiende las peticiones mientras la aplicación esté abierta.</summary>
    /// <param name="stop">Para el servidor de esa carpeta si es suyo, y devuelve si lo era.</param>
    public static async Task ListenAsync(Func<string, Task<bool>> stop)
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);

                using var reader = new StreamReader(pipe, leaveOpen: true);
                await using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };

                if (await reader.ReadLineAsync().ConfigureAwait(false) is { } directory)
                    await writer.WriteLineAsync(await stop(directory).ConfigureAwait(false) ? Accepted : "no").ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                SessionLog.Write(LogLevel.Error, ex.ToString());
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
        }
    }
}
