using System.IO.Compression;

namespace McServerManager.Core;

public static class JavaInstaller
{
    /// <summary>Descomprime el runtime una sola vez y devuelve la ruta a java.exe.</summary>
    /// <param name="archive">El .zip de Java ya descargado.</param>
    /// <param name="runExtraction">
    /// Envuelve la descompresión, solo cuando hace falta, para que la interfaz muestre que está en ello.
    /// </param>
    public static string EnsureExtracted(string archive, Action<Action>? runExtraction = null)
    {
        var directory = Path.ChangeExtension(archive, null);

        if (!Directory.Exists(directory))
            Extract(archive, directory, runExtraction ?? (extract => extract()));

        // El zip trae una carpeta raíz cuyo nombre cambia entre versiones, así que se busca.
        return Directory
            .EnumerateFiles(directory, "java.exe", SearchOption.AllDirectories)
            .FirstOrDefault(file => Path.GetFileName(Path.GetDirectoryName(file)) == "bin")
            ?? throw new InvalidDataException(string.Format(Strings.JavaNotFound, directory));
    }

    private static void Extract(string archive, string directory, Action<Action> runExtraction)
    {
        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogExtracting, archive));

        // Igual que en las descargas: solo se renombra al nombre final si termina bien.
        var temporaryDirectory = $"{directory}.{Environment.ProcessId}.tmp";

        runExtraction(() => ZipFile.ExtractToDirectory(archive, temporaryDirectory, overwriteFiles: true));

        Directory.Move(temporaryDirectory, directory);
    }
}
