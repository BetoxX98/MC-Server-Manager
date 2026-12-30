using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace McServerManager.App.Pages;

/// <summary>Un servidor: consola, server.properties y jugadores.</summary>
internal sealed partial class DetailPage : UserControl, IPage
{
    private readonly ServerService _servers;
    private readonly ServerEntry _server;
    private readonly ServerType _type;

    // Las listas de operadores y baneados cambian en disco un momento después de cada comando.
    private readonly DispatcherQueueTimer _playersRefresh;

    private const string CopyGlyph = "\uE8C8";
    private const string CopiedGlyph = "\uE73E";

    // Lo que dura la marca de "copiado" antes de volver al icono de copiar.
    private readonly DispatcherQueueTimer _copied;

    public DetailPage(ServerService servers, ServerEntry server)
    {
        _servers = servers;
        _server = server;
        InitializeComponent();

        SettingsPanel.SaveChanges = changes => Try(() => _servers.SaveProperties(_server, changes));
        _type = ServerCatalog.TypeOf(Directory);
        VersionText.Text = server.Version;
        TypeText.Text = _type.ToString();
        ModsButton.Visibility = Visible(_type == ServerType.Fabric);

        _copied = DispatcherQueue.CreateTimer();
        _copied.Interval = TimeSpan.FromSeconds(2);
        _copied.IsRepeating = false;
        _copied.Tick += (_, _) => CopyIcon.Glyph = CopyGlyph;

        _playersRefresh = DispatcherQueue.CreateTimer();
        _playersRefresh.Interval = TimeSpan.FromSeconds(1);
        _playersRefresh.Tick += (_, _) => PlayersPanel.Update(_servers, _server);
    }

    public string Title => _server.Name;

    private string Directory => _servers.DirectoryOf(_server);

    public void Show()
    {
        _servers.Changed += Refresh;
        Refresh();
        _playersRefresh.Start();
    }

    public void Hide()
    {
        _servers.Changed -= Refresh;
        _playersRefresh.Stop();
        Output.Lines = null;
    }

    private void Refresh()
    {
        var state = _servers.StateOf(_server);
        var isBusy = state is ServerState.Starting or ServerState.Stopping;

        Badge.State = state;
        Busy.IsIndeterminate = isBusy;
        Busy.Visibility = Visible(isBusy);
        var isExternal = _servers.IsExternal(_server);

        StartButton.Visibility = Visible(!_servers.IsAnyRunning);
        StopButton.Visibility = Visible(state == ServerState.Running);
        RestartButton.Visibility = Visible(state == ServerState.Running);
        CopyButton.Visibility = Visible(state == ServerState.Running);
        var needsRestart = _servers.NeedsRestart(_server);
        RestartNotice.IsOpen = needsRestart;
        RestartNotice.Visibility = Visible(needsRestart);
        CommandBox.Visibility = Visible(_servers.IsOwn(_server));
        ExternalNotice.Visibility = Visible(isExternal);

        // La consola es del servidor encendido o del último que lo estuvo.
        var lines = _servers.ConsoleOwner == _server && !isExternal ? _servers.Console : null;

        if (!ReferenceEquals(Output.Lines, lines))
            Output.Lines = lines;

        PlayersPanel.Update(_servers, _server);
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    #region Actions

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_servers.Start(_server) is { } error)
            await ShowErrorAsync(error);
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (await _servers.StopAsync(_server) is { } error)
            await ShowErrorAsync(error);
    }

    private async void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (await _servers.RestartAsync(_server) is { } error)
            await ShowErrorAsync(error);
    }

    // Devuelve el error si no se puede guardar.
    private static string? Try(Action save)
    {
        try
        {
            save();
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return ex.Message;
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

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (await Shell.CopyAddressAsync(Directory) is { } error)
        {
            await ShowErrorAsync(error);
            return;
        }

        CopyIcon.Glyph = CopiedGlyph;
        _copied.Stop();
        _copied.Start();
    }

    private void OnFolderClick(object sender, RoutedEventArgs e) => Shell.OpenFolder(Directory);

    private void OnModsClick(object sender, RoutedEventArgs e) => Shell.OpenFolder(Path.Combine(Directory, "mods"));

    private void OnCommandKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || string.IsNullOrWhiteSpace(CommandBox.Text))
            return;

        _servers.Send(CommandBox.Text);
        CommandBox.Text = "";
        e.Handled = true;
    }

    private void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        // La primera selección llega mientras se construye el XAML.
        if (PlayersPanel is null)
            return;

        ConsolePanel.Visibility = Visible(sender.SelectedItem == ConsoleTab);
        SettingsPanel.Visibility = Visible(sender.SelectedItem == SettingsTab);
        PlayersPanel.Visibility = Visible(sender.SelectedItem == PlayersTab);

        // Con cambios sin guardar se dejan como están; al salir del servidor se pierden.
        if (sender.SelectedItem == SettingsTab && !SettingsPanel.HasChanges)
            SettingsPanel.Load(Directory, _server.Version);
    }

    #endregion
}
