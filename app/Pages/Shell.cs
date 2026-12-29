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

    public static void CopyAddress(string serverDirectory) =>
        Copy(Network.LocalAddress(ServerProperties.Port(serverDirectory)));

    public static void Copy(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }
}
