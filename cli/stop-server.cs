#:package Spectre.Console@0.57.2
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Globalization;
using McServerManager.Core;
using Spectre.Console;

// Para un servidor encendido, lo haya abierto la aplicación, un script o su start.bat.
// Devuelve 0 si queda parado (o no había ninguno encendido) y 1 si hay un error.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
    SessionLog.Write(LogLevel.Info, "Stop session started.");

    var paths = AppPaths.FromScriptDirectory();
    var running = ServerCatalog.Find(paths)
        .Where(server => ServerControl.IsRunning(paths.ServerDirectory(server.Version, server.Name)))
        .ToList();

    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");
    ConsoleUi.ShowHeader();

    if (running.Count == 0)
    {
        ConsoleUi.ShowWarning("There are no running servers.");
        return 0;
    }

    var parameters = ServerParameters.Parse(args, running);

    if (parameters.Errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(parameters.Errors);
        return 1;
    }

    var (version, name) = ConsoleUi.ResolveServer(parameters, running, "stop");

    await AnsiConsole.Status().StartAsync(
        "Stopping the server...", _ => ServerControl.StopAsync(paths.ServerDirectory(version, name)));

    AnsiConsole.MarkupLineInterpolated($"[green]{name}[/] ({version}) stopped.");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}
