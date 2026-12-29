#:package Spectre.Console@0.57.2
#:include shared/common.cs

using System.ComponentModel;
using Spectre.Console;

#region Entry point

// Arranca un servidor ya creado. Devuelve 0 si todo va bien y 1 si hay un error controlado
// o no hay ningún servidor.
try
{
    SessionLog.Write(LogLevel.Info, "Start session started.");

    // 1. Buscar los servidores creados.
    var paths = AppPaths.FromScriptDirectory();
    var servers = ServerCatalog.Find(paths);
    SessionLog.Write(LogLevel.Info, $"Found {servers.Count} servers.");

    // 2. Validar los parámetros antes de hacer nada.
    SessionLog.Write(LogLevel.Info, $"Arguments: {string.Join(' ', args)}");
    var parameters = StartParameters.Parse(args, servers);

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
    var version = parameters.Version ?? ConsoleUi.AskVersion(ServerCatalog.Versions(servers, parameters.Name));
    var name = parameters.Name ?? ConsoleUi.AskServer(ServerCatalog.Names(servers, version));

    // 4. Arrancarlo con los parámetros guardados en su start.bat.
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

#region Parameters

/// <summary>Valores recibidos por parámetro. Un null significa que no se ha indicado.</summary>
record StartParameters(string? Version, string? Name, IReadOnlyList<string> Errors)
{
    public static StartParameters Parse(string[] args, IReadOnlyList<ServerEntry> servers)
    {
        var line = CommandLine.Parse(args, options: ["--version", "--name"], flags: ["--unattended"]);

        var version = line.Choice("--version", ServerCatalog.Versions(servers));

        // Con una versión válida, el nombre se busca solo dentro de ella.
        var name = line.Choice("--name", ServerCatalog.Names(servers, version));

        if (line.Has("--unattended"))
        {
            if (line.Value("--version") is null)
                line.Errors.Add("--version is required with --unattended.");

            if (line.Value("--name") is null)
                line.Errors.Add("--name is required with --unattended.");
        }

        return new StartParameters(version, name, line.Errors);
    }
}

#endregion

#region Server catalog

record ServerEntry(string Version, string Name);

static class ServerCatalog
{
    /// <summary>Servidores de servers/&lt;versión&gt;/&lt;nombre&gt;/ que se pueden arrancar.</summary>
    public static IReadOnlyList<ServerEntry> Find(AppPaths paths)
    {
        if (!Directory.Exists(paths.ServersDirectory))
            return [];

        // Sin start.bat no es un servidor creado por este programa (o quedó a medias).
        return Directory
            .EnumerateDirectories(paths.ServersDirectory)
            .SelectMany(versionDirectory => Directory.EnumerateDirectories(versionDirectory))
            .Where(directory => File.Exists(Path.Combine(directory, ServerLauncher.StartScript)))
            .Select(directory => new ServerEntry(
                Path.GetFileName(Path.GetDirectoryName(directory)!),
                Path.GetFileName(directory)))
            .ToList();
    }

    /// <summary>Versiones con servidores, de la más nueva a la más antigua.</summary>
    public static IReadOnlyList<string> Versions(IReadOnlyList<ServerEntry> servers, string? withName = null) =>
        servers
            .Where(server => withName is null || server.Name.Equals(withName, StringComparison.OrdinalIgnoreCase))
            .Select(server => server.Version)
            .Distinct()
            .OrderByDescending(version => System.Version.TryParse(version, out var parsed) ? parsed : new Version())
            .ToList();

    /// <summary>Nombres de los servidores de una versión, o de todas si no se indica.</summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<ServerEntry> servers, string? version) =>
        servers
            .Where(server => version is null || server.Version == version)
            .Select(server => server.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
}

#endregion

#region Console UI

static partial class ConsoleUi
{
    private const int ItemsPerPage = 15;

    public static string AskVersion(IReadOnlyList<string> versions) =>
        AskFromList("Which [green]Minecraft version[/]?", versions);

    public static string AskServer(IReadOnlyList<string> servers) =>
        AskFromList("Which [green]server[/] do you want to start?", servers);

    public static void ShowStarting(string version, string name) =>
        AnsiConsole.MarkupLineInterpolated($"Starting [green]{name}[/] ({version}) in a new window...");

    private static string AskFromList(string title, IReadOnlyList<string> items) =>
        AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title(title)
                .PageSize(ItemsPerPage)
                .EnableSearch()
                .UseConverter(item => Markup.Escape(item))
                .AddChoices(items));
}

#endregion
