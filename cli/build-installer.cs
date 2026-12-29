#:package Spectre.Console@0.57.2
#:project ../shared/McServerManager.Core.csproj
#:include common.cs

using System.Diagnostics;
using System.Globalization;
using McServerManager.Core;
using Spectre.Console;

// Publica la aplicación y genera el instalador en artifacts/. Devuelve 0 si lo genera y 1 si no.
try
{
    // El script está en inglés: los mensajes de la librería, también.
    CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

    SessionLog.WriteFailed += Console.Error.WriteLine;
    SessionLog.Write(LogLevel.Info, "Installer build session started.");
    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");

    var line = CommandLine.Parse(args, options: [], flags: []);
    ConsoleUi.ShowHeader();

    if (line.Errors.Count > 0)
    {
        ConsoleUi.ShowParameterErrors(line.Errors);
        return 1;
    }

    var paths = AppPaths.FromScriptDirectory();

    if (FindInnoSetup() is not { } compiler)
    {
        ConsoleUi.ShowError("Inno Setup 6 is not installed. Install it with: winget install JRSoftware.InnoSetup");
        return 1;
    }

    // Se parte de cero para no empaquetar restos de una publicación anterior.
    if (Directory.Exists(paths.PublishDirectory))
        Directory.Delete(paths.PublishDirectory, recursive: true);

    // Con .NET incluido: el equipo de destino no necesita instalar nada.
    Run("dotnet",
    [
        "publish", paths.AppProject, "--configuration", "Release", "--runtime", "win-x64", "--self-contained", "true",
        "-p:Platform=x64", "--output", paths.PublishDirectory
    ]);

    Run(compiler, [$"/DPublishDir={paths.PublishDirectory}", paths.InstallerScript]);

    AnsiConsole.MarkupLineInterpolated($"[green]Installer created in {paths.ArtifactsDirectory}[/]");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                               or System.ComponentModel.Win32Exception)
{
    SessionLog.Write(LogLevel.Error, ex.ToString());
    ConsoleUi.ShowError(ex.Message);
    return 1;
}

// Instalado solo para el usuario o para todo el equipo.
static string? FindInnoSetup() =>
    new[]
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
    }
    .Select(folder => Path.Combine(folder, "Inno Setup 6", "ISCC.exe"))
    .FirstOrDefault(File.Exists);

// La salida del proceso se ve tal cual en la consola.
static void Run(string fileName, IEnumerable<string> arguments)
{
    using var process = Process.Start(new ProcessStartInfo(fileName, arguments))!;
    process.WaitForExit();

    if (process.ExitCode != 0)
        throw new InvalidOperationException($"{Path.GetFileName(fileName)} failed with exit code {process.ExitCode}.");
}
