using McServerManager.Core;
using McServerManager.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace McServerManager.App.Pages;

internal sealed partial class SettingsPage : UserControl, IPage
{
    private readonly SettingsService _settings;
    private readonly ServerService _servers;
    private readonly nint _window;

    public SettingsPage(SettingsService settings, ServerService servers, nint window)
    {
        _settings = settings;
        _servers = servers;
        _window = window;
        InitializeComponent();

        // En el mismo orden que AppTheme.
        ThemeBox.ItemsSource = new List<string> { Strings.ThemeWindows, Strings.ThemeLight, Strings.ThemeDark };
        ThemeBox.SelectedIndex = (int)settings.Current.Theme;
        // En el mismo orden que AppLanguage.
        LanguageBox.ItemsSource = new List<string> { Strings.LanguageWindows, Strings.LanguageEnglish, Strings.LanguageSpanish };
        LanguageBox.SelectedIndex = (int)settings.Current.Language;

        TraySwitch.IsOn = settings.Current.TrayIcon;
        StartupSwitch.IsOn = StartupService.IsEnabled;
    }

    public event Action? ExitRequested;

    public string Title => Strings.Settings;

    public void Show()
    {
        _servers.Changed += Refresh;
        Refresh();
    }

    public void Hide() => _servers.Changed -= Refresh;

    private void Refresh()
    {
        FolderCard.Description = _servers.Paths.ServersDirectory;

        // Con un servidor encendido o creándose no se puede cambiar de carpeta.
        FolderButton.Visibility = !_servers.IsAnyRunning && !_servers.IsCreating ? Visibility.Visible : Visibility.Collapsed;

        // Cambiar de idioma rehace las pantallas, y se perdería el avance de una creación.
        LanguageCard.Visibility = _servers.IsCreating ? Visibility.Collapsed : Visibility.Visible;

        StartupCard.Description = _settings.Current.TrayIcon
            ? Strings.StartWithWindowsHint
            : Strings.StartWithWindowsWindowHint;
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();

    private void OnModpacksClick(object sender, RoutedEventArgs e) => Shell.OpenFolder(_servers.Paths.ModpacksRoot);

    private async void OnFolderClick(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _window);

        if (await picker.PickSingleFolderAsync() is { } folder)
        {
            _settings.Save(_settings.Current with { ServersFolder = folder.Path });
            Refresh();
        }
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        // Mientras se inicializa puede llegar -1.
        if (ThemeBox.SelectedIndex >= 0)
            _settings.Save(_settings.Current with { Theme = (AppTheme)ThemeBox.SelectedIndex });
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LanguageBox.SelectedIndex >= 0)
            _settings.Save(_settings.Current with { Language = (AppLanguage)LanguageBox.SelectedIndex });
    }

    private void OnTrayToggled(object sender, RoutedEventArgs e)
    {
        _settings.Save(_settings.Current with { TrayIcon = TraySwitch.IsOn });
        Refresh();
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (StartupSwitch.IsOn != StartupService.IsEnabled)
            StartupService.IsEnabled = StartupSwitch.IsOn;
    }
}
