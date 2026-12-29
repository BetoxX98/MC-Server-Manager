using System.IO.Compression;
using System.Text.Json;

namespace McServerManager.Core;

#region Models

// Contenido de modrinth.index.json, el índice que lleva dentro un .mrpack.
public record ModpackIndex(string Name, IReadOnlyList<ModpackFile> Files);

public record ModpackFile(string Path, ModpackHashes Hashes, IReadOnlyList<Uri> Downloads, ModpackEnvironment? Env = null);

public record ModpackHashes(string Sha1);

public record ModpackEnvironment(string Server);

#endregion

#region Modpack

/// <summary>Un .mrpack: un zip con el índice de mods y los ficheros de configuración.</summary>
public record Modpack(string Archive, ModpackIndex Index)
{
    private const string IndexEntry = "modrinth.index.json";

    public IEnumerable<ModpackFile> ServerFiles =>
        Index.Files.Where(file => file.Env?.Server != "unsupported");

    public static Modpack Load(string archive)
    {
        using var zip = ZipFile.OpenRead(archive);
        var entry = zip.GetEntry(IndexEntry)
                    ?? throw new InvalidDataException(string.Format(Strings.ModpackNoIndex, archive, IndexEntry));

        using var stream = entry.Open();
        var index = JsonSerializer.Deserialize<ModpackIndex>(stream, JsonSerializerOptions.Web)
                    ?? throw new InvalidDataException(string.Format(Strings.ModpackEmptyIndex, archive));

        // El índice viene de fuera y sus valores acaban en rutas y descargas: se validan.
        var isValid = index.Files is not null && index.Files.All(file =>
            !string.IsNullOrEmpty(file.Path)
            && file.Hashes?.Sha1 is { Length: 40 } sha1 && sha1.All(char.IsAsciiHexDigit)
            && file.Downloads is [{ Scheme: "https" }, ..]);

        return isValid
            ? new Modpack(archive, index)
            : throw new InvalidDataException(string.Format(Strings.ModpackInvalidIndex, archive));
    }
}

#endregion

#region Installation

public static class ModpackInstaller
{
    // El orden importa: server-overrides pisa lo que venga en overrides.
    private static readonly string[] OverrideFolders = ["overrides/", "server-overrides/"];

    public static void Install(Modpack modpack, string serverDirectory, AppPaths paths)
    {
        Directory.CreateDirectory(serverDirectory);

        CopyMods(modpack, serverDirectory, paths);
        ExtractOverrides(modpack, serverDirectory);

        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogModpackInstalled, modpack.Archive));
    }

    private static void CopyMods(Modpack modpack, string serverDirectory, AppPaths paths)
    {
        foreach (var file in modpack.ServerFiles)
            File.Copy(paths.CachedMod(file), PrepareDestination(serverDirectory, file.Path), overwrite: true);
    }

    private static void ExtractOverrides(Modpack modpack, string serverDirectory)
    {
        using var zip = ZipFile.OpenRead(modpack.Archive);

        foreach (var folder in OverrideFolders)
        {
            var files = zip.Entries.Where(entry =>
                entry.FullName.StartsWith(folder, StringComparison.Ordinal) && !entry.FullName.EndsWith('/'));

            foreach (var entry in files)
            {
                var destination = PrepareDestination(serverDirectory, entry.FullName[folder.Length..]);
                entry.ExtractToFile(destination, overwrite: true);
            }
        }
    }

    // Impide que una ruta del modpack (con "..", por ejemplo) escriba fuera del servidor.
    private static string PrepareDestination(string serverDirectory, string relativePath)
    {
        var root = Path.GetFullPath(serverDirectory) + Path.DirectorySeparatorChar;
        var destination = Path.GetFullPath(Path.Combine(root, relativePath));

        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(string.Format(Strings.ModpackUnsafePath, relativePath));

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        return destination;
    }
}

#endregion
