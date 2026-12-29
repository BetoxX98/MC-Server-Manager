using Microsoft.Win32;

namespace McServerManager.App.Services;

/// <summary>Arranque con Windows (clave Run del usuario). Desactivado mientras no se active.</summary>
internal static class StartupService
{
    /// <summary>Con este argumento la app arranca solo en la bandeja.</summary>
    public const string BackgroundArgument = "--background";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "McServerManager";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);

            if (value)
                key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {BackgroundArgument}");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
