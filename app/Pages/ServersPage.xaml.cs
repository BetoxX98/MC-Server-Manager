using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App.Pages;

/// <summary>"Mis servidores": la página principal.</summary>
internal sealed partial class ServersPage : UserControl, IPage
{
    private readonly ServerService _servers;

    public ServersPage(ServerService servers)
    {
        _servers = servers;
        InitializeComponent();
    }

    public event Action? CreateRequested;

    public event Action? SettingsRequested;

    public event Action<ServerEntry>? ServerRequested;

    public string Title => Strings.MyServers;

    public void Show()
    {
        _servers.Changed += Refresh;
        Refresh();
    }

    public void Hide() => _servers.Changed -= Refresh;

    private void Refresh()
    {
        var rows = _servers.Find().Select(server => new ServerRow(_servers, server)).ToList();
        List.ItemsSource = rows;
        Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static ServerEntry EntryOf(object sender) => ((ServerRow)((Button)sender).Tag).Entry;

    private void OnCreateClick(object sender, RoutedEventArgs e) => CreateRequested?.Invoke();

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnServerClick(object sender, RoutedEventArgs e) => ServerRequested?.Invoke(EntryOf(sender));

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_servers.Start(EntryOf(sender)) is { } error)
            await ShowErrorAsync(error);
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (await _servers.StopAsync(EntryOf(sender)) is { } error)
            await ShowErrorAsync(error);
    }

    private async void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (await _servers.RestartAsync(EntryOf(sender)) is { } error)
            await ShowErrorAsync(error);
    }

    private void OnFolderClick(object sender, RoutedEventArgs e) => Shell.OpenFolder(_servers.DirectoryOf(EntryOf(sender)));

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        var server = EntryOf(sender);
        var answer = await new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = string.Format(Strings.DeleteTitle, server.Name),
            Content = Strings.DeleteMessage,
            PrimaryButtonText = Strings.Delete,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Close
        }.ShowAsync();

        if (answer != ContentDialogResult.Primary)
            return;

        try
        {
            _servers.Delete(server);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            await ShowErrorAsync(ex.Message);
        }
    }

    private async Task ShowErrorAsync(string message)
    {
        // Parar o reiniciar tarda: puede que ya no se esté en la página.
        if (XamlRoot is null)
            return;

        await new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = Strings.Error,
            Content = message,
            CloseButtonText = Strings.Ok
        }.ShowAsync();
    }
}
