using System.Security.Cryptography;

namespace McServerManager.Core;

/// <summary>
/// Avance de la descarga de un fichero. Las llamadas son síncronas y en orden, así que quien lo
/// implemente puede actualizar su interfaz sin más.
/// </summary>
public interface IDownloadProgress
{
    /// <summary>El fichero ya estaba en la caché: no se descarga.</summary>
    void AlreadyDownloaded();

    /// <summary>Empieza la descarga. Un tamaño null significa que no se conoce.</summary>
    void Started(long? totalBytes);

    void Advanced(int bytes);
}

public class Downloader(HttpClient http)
{
    private const int BufferSize = 81_920;
    private const string PartialSuffix = ".part";

    /// <summary>Descarga el fichero solo si todavía no existe en disco.</summary>
    public async Task EnsureFileAsync(
        Uri url, string destination, string label, IDownloadProgress progress,
        string? expectedSha1 = null, string? expectedSha256 = null)
    {
        if (File.Exists(destination))
        {
            SessionLog.Write(LogLevel.Info, string.Format(Strings.LogAlreadyDownloaded, label, destination));
            progress.AlreadyDownloaded();
            return;
        }

        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogDownloading, label, url));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await DownloadAsync(url, destination, progress, expectedSha1, expectedSha256);
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogSaved, label, destination));
    }

    private async Task DownloadAsync(
        Uri url, string destination, IDownloadProgress progress, string? expectedSha1, string? expectedSha256)
    {
        // ResponseHeadersRead evita cargar el fichero entero en memoria antes de escribirlo.
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        progress.Started(response.Content.Headers.ContentLength);

        // Se escribe en un fichero temporal para que una descarga interrumpida
        // nunca se confunda con una ya completada.
        var partialFile = destination + PartialSuffix;

        await using (var source = await response.Content.ReadAsStreamAsync())
        await using (var target = File.Create(partialFile))
        {
            await CopyWithProgressAsync(source, target, progress);
        }

        if (expectedSha1 is not null)
            Verify(partialFile, SHA1.HashData, expectedSha1);

        if (expectedSha256 is not null)
            Verify(partialFile, SHA256.HashData, expectedSha256);

        File.Move(partialFile, destination, overwrite: true);
    }

    private static void Verify(string file, Func<Stream, byte[]> hash, string expected)
    {
        using (var stream = File.OpenRead(file))
        {
            if (Convert.ToHexString(hash(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                return;
        }

        File.Delete(file);
        throw new InvalidDataException(string.Format(Strings.CorruptDownload, file));
    }

    private static async Task CopyWithProgressAsync(Stream source, Stream target, IDownloadProgress progress)
    {
        var buffer = new byte[BufferSize];
        int bytesRead;

        while ((bytesRead = await source.ReadAsync(buffer)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, bytesRead));
            progress.Advanced(bytesRead);
        }
    }
}
