#:package Spectre.Console@0.57.2
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Globalization;
using McServerManager.Core;
using Spectre.Console;

// Borra un servidor con su mundo. Si está encendido, antes hay que pararlo.
// Devuelve 0 si lo borra (o el usuario cancela) y 1 si hay un error o no hay ninguno.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
    SessionLog.Write(LogLevel.Info, "Delete session started.");

    var paths = AppPaths.FromScriptDirectory();
    var servers = ServerCatalog.Find(paths);

    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");
    var parameters = ServerParameters.Parse(args, servers, "--stop");

    ConsoleUi.ShowHeader();

    if (servers.Count == 0)
    {
        ConsoleUi.ShowWarning("There are no servers to delete.");
        return 1;
    }

    if (parameters.Errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(parameters.Errors);
        return 1;
    }

    var (version, name) = ConsoleUi.ResolveServer(parameters, servers, "delete");
    var directory = paths.ServerDirectory(version, name);
    var isRunning = ServerControl.IsRunning(directory);

    // Desatendido no pregunta: para pararlo hay que pedirlo con --stop.
    if (isRunning && !parameters.Stop)
    {
        if (parameters.Unattended)
        {
            SessionLog.Write(LogLevel.Error, "The server is running and --stop was not given.");
            ConsoleUi.ShowError("The server is running. Add --stop to stop it before deleting.");
            return 1;
        }

        if (!AnsiConsole.Confirm($"{Markup.Escape(name)} is running. Stop it?", defaultValue: false))
        {
            ConsoleUi.ShowWarning("Nothing was deleted.");
            return 0;
        }
    }

    if (!parameters.Unattended
        && !AnsiConsole.Confirm($"Delete {Markup.Escape(name)} ({version}) and its world? This cannot be undone.", defaultValue: false))
    {
        ConsoleUi.ShowWarning("Nothing was deleted.");
        return 0;
    }

    if (isRunning)
        await AnsiConsole.Status().StartAsync("Stopping the server...", _ => ServerControl.StopAsync(directory));

    ServerControl.Delete(directory);
    AnsiConsole.MarkupLineInterpolated($"[green]{name}[/] ({version}) deleted.");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}
