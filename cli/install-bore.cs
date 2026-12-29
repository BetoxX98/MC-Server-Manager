#:package Spectre.Console@0.57.2
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Globalization;
using System.Text.Json;
using McServerManager.Core;
using Spectre.Console;

// Comprueba si Bore está instalado y, si no, lo instala. Devuelve 0 si queda instalado y 1 si hay un error.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
    SessionLog.Write(LogLevel.Info, "Bore installation session started.");
    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");

    var line = CommandLine.Parse(args, options: [], flags: []);
    ConsoleUi.ShowHeader();

    if (line.Errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(line.Errors);
        return 1;
    }

    var paths = AppPaths.FromScriptDirectory();
    var release = VersionCatalog.LoadBore(paths.CatalogFile);

    if (BoreInstaller.IsInstalled(paths, release))
    {
        AnsiConsole.MarkupLineInterpolated($"[green]Bore {release.Version} is already installed.[/]");
        return 0;
    }

    ConsoleUi.ShowWarning($"Bore {release.Version} is not installed. Installing it...");

    using var http = new HttpClient();

    await ConsoleUi.RunWithProgressAsync(progress => BoreInstaller.InstallAsync(
        paths, release, new Downloader(http), new TaskProgress(progress, $"Bore {release.Version}")));

    AnsiConsole.MarkupLineInterpolated($"[green]Bore {release.Version} installed.[/]");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                               or TaskCanceledException or JsonException or InvalidDataException)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}
