#:package Spectre.Console@0.57.2
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Globalization;
using System.ComponentModel;
using McServerManager.Core;
using Spectre.Console;

#region Entry point

// Arranca un servidor ya creado. Devuelve 0 si todo va bien y 1 si hay un error controlado
// o no hay ningún servidor.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
    SessionLog.Write(LogLevel.Info, "Start session started.");

    // 1. Buscar los servidores creados.
    var paths = AppPaths.FromScriptDirectory();
    var servers = ServerCatalog.Find(paths);
    SessionLog.Write(LogLevel.Info, $"Found {servers.Count} servers.");

    // 2. Validar los parámetros antes de hacer nada.
    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");
    var parameters = ServerParameters.Parse(args, servers);

    ConsoleUi.ShowHeader();

    if (servers.Count == 0)
    {
        SessionLog.Write(LogLevel.Error, "There are no servers to start.");
        ConsoleUi.ShowWarning("There are no servers yet. Create one with create-server.cs.");
        return 1;
    }

    if (parameters.Errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(parameters.Errors);
        return 1;
    }

    // 3. Preguntar lo que no haya llegado por parámetro: primero la versión y luego el servidor.
    var (version, name) = ConsoleUi.ResolveServer(parameters, servers, "start");

    // 4. Solo puede haber uno encendido, lo haya abierto quien lo haya abierto.
    if (ServerControl.FindRunning(paths) is { } running)
    {
        SessionLog.Write(LogLevel.Error, $"Another server is running: {running.Version}/{running.Name}.");
        ConsoleUi.ShowWarning($"{running.Name} ({running.Version}) is already running. Stop it with stop-server.cs.");
        return 1;
    }

    // 5. Arrancarlo con los parámetros guardados en su start.bat.
    ConsoleUi.ShowStarting(version, name);
    ServerLauncher.Start(paths.ServerDirectory(version, name));
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}
catch (Exception ex)
{
    // Un error no previsto también debe quedar registrado antes de que el script termine.
    SessionLog.Write(LogLevel.Error, $"Unexpected error: {ex}");
    throw;
}

#endregion

static partial class ConsoleUi
{
    public static void ShowStarting(string version, string name) =>
        AnsiConsole.MarkupLineInterpolated($"Starting [green]{name}[/] ({version}) in a new window...");
}
