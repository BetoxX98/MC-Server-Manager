using System.IO.Compression;

namespace McServerManager.Core;

/// <summary>La versión de Bore que se instala, tal y como está en versions.json.</summary>
public record BoreRelease(string Version, Uri Url, string Sha256);

/// <summary>Instala Bore (https://github.com/ekzhang/bore) en bore/&lt;versión&gt;/, sin tocar el sistema.</summary>
public static class BoreInstaller
{
    private const string Executable = "bore.exe";

    public static string ExecutablePath(AppPaths paths, BoreRelease release) =>
        Path.Combine(paths.BoreDirectory(release), Executable);

    public static bool IsInstalled(AppPaths paths, BoreRelease release) => File.Exists(ExecutablePath(paths, release));

    /// <summary>Descarga y descomprime Bore si todavía no está.</summary>
    public static async Task InstallAsync(
        AppPaths paths, BoreRelease release, Downloader downloader, IDownloadProgress progress)
    {
        if (IsInstalled(paths, release))
        {
            progress.AlreadyDownloaded();
            return;
        }

        var archive = paths.BoreArchive(release);
        await downloader.EnsureFileAsync(release.Url, archive, $"Bore {release.Version}", progress, expectedSha256: release.Sha256);

        var directory = paths.BoreDirectory(release);
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogExtracting, archive));

        // Igual que con Java: solo se renombra al nombre final si termina bien.
        var temporaryDirectory = $"{directory}.{Environment.ProcessId}.tmp";
        ZipFile.ExtractToDirectory(archive, temporaryDirectory, overwriteFiles: true);

        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);

        Directory.Move(temporaryDirectory, directory);

        if (!IsInstalled(paths, release))
            throw new InvalidDataException(string.Format(Strings.CorruptDownload, archive));
    }
}
