using System.Globalization;
using System.Text.Json;
using McServerManager.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace McServerManager.App.Services;

internal enum AppTheme
{
    Windows,
    Light,
    Dark
}

internal enum AppLanguage
{
    Windows,
    English,
    Spanish
}

/// <param name="TrayIcon">Con icono en la bandeja la app sigue en segundo plano al cerrar la ventana.</param>
internal sealed record AppSettings(
    string? ServersFolder = null,
    AppTheme Theme = AppTheme.Windows,
    AppLanguage Language = AppLanguage.Windows,
    bool TrayIcon = true);

/// <summary>Ajustes de la aplicación en %APPDATA%. Se guardan al momento.</summary>
internal sealed class SettingsService
{
    private readonly string _file = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "McServerManager", "settings.json");

    public SettingsService()
    {
        Current = Load();
        ApplyLanguage();
    }

    public event Action? Changed;

    public AppSettings Current { get; private set; }

    public ElementTheme ElementTheme => Current.Theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default
    };

    public TitleBarTheme TitleBarTheme => Current.Theme switch
    {
        AppTheme.Light => TitleBarTheme.Light,
        AppTheme.Dark => TitleBarTheme.Dark,
        _ => TitleBarTheme.UseDefaultAppMode
    };

    public void Save(AppSettings settings)
    {
        if (settings == Current)
            return;

        Current = settings;
        ApplyLanguage();

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }

        Changed?.Invoke();
    }

    // Con null, los textos salen en el idioma de Windows.
    private void ApplyLanguage() => Strings.Culture = Current.Language switch
    {
        AppLanguage.English => CultureInfo.GetCultureInfo("en"),
        AppLanguage.Spanish => CultureInfo.GetCultureInfo("es"),
        _ => null
    };

    private AppSettings Load()
    {
        try
        {
            return File.Exists(_file)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_file)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return new AppSettings();
        }
    }
}
