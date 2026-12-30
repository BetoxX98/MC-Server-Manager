using System.Diagnostics;
using McServerManager.Core;
using Windows.ApplicationModel.DataTransfer;

namespace McServerManager.App.Pages;

/// <summary>Las acciones con Windows que comparten varias páginas.</summary>
internal static class Shell
{
    public static void OpenFolder(string directory)
    {
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
    }

    /// <summary>Copia la dirección pública. Devuelve el error si no se ha podido averiguar.</summary>
    public static async Task<string?> CopyAddressAsync(string serverDirectory)
    {
        try
        {
            CopyText(await Network.PublicAddressAsync(ServerProperties.Port(serverDirectory)));
            return null;
        }
        catch (HttpRequestException ex)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return Strings.CouldNotGetAddress;
        }
    }

    public static void CopyText(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }
}
