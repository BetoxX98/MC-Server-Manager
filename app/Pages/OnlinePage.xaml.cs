using System.Text.Json;
using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App.Pages;

/// <summary>Una conexión tal y como se pinta en la lista.</summary>
public sealed record TunnelRow(BoreTunnel Tunnel)
{
    public string Name => Tunnel.Settings.Alias.Length > 0 ? Tunnel.Settings.Alias : Local;

    public string Detail => Tunnel.State switch
    {
        TunnelState.Open => $"{Tunnel.Address} · {Local}",
        TunnelState.Connecting => $"{Strings.Connecting} · {Local}",
        _ when Tunnel.Settings.PublicPort is { } port =>
            $"{Strings.Inactive} · {Local} · {string.Format(Strings.PublicPortFormat, port)}",
        _ => $"{Strings.Inactive} · {Local}"
    };

    public string Error => Tunnel.Error is { } error ? $"Bore: {error}" : "";

    public Visibility ErrorVisibility => Visible(Tunnel.Error is not null);

    public Visibility CopyVisibility => Visible(Tunnel.State == TunnelState.Open);

    public Visibility StartVisibility => Visible(Tunnel.State == TunnelState.Stopped);

    public Visibility StopVisibility => Visible(Tunnel.State != TunnelState.Stopped);

    private string Local => string.Format(Strings.LocalPortFormat, Tunnel.Settings.LocalPort);

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>La configuración online: instalar Bore y manejar sus conexiones.</summary>
internal sealed partial class OnlinePage : UserControl, IPage
{
    // Se puede salir de la página mientras se instala: al volver se espera a la misma instalación.
    private static Task? _installing;

    private readonly AppPaths _paths;
    private readonly TunnelService _tunnels;

    public OnlinePage(AppPaths paths, TunnelService tunnels)
    {
        _paths = paths;
        _tunnels = tunnels;
        InitializeComponent();
    }

    public string Title => Strings.Online;

    public async void Show()
    {
        _tunnels.Changed += Refresh;
        Refresh();
        await InstallAsync(start: false);
    }

    public void Hide() => _tunnels.Changed -= Refresh;

    private async void OnInstallClick(object sender, RoutedEventArgs e) => await InstallAsync(start: true);

    /// <summary>Pone la página al día y, si se pide o ya está en marcha, instala Bore.</summary>
    private async Task InstallAsync(bool start)
    {
        try
        {
            var release = VersionCatalog.LoadBore(_paths.CatalogFile);
            Failure.IsOpen = false;

            if (start && _installing is not { IsCompleted: false })
                _installing = DownloadAsync(_paths, release);

            if (_installing is { IsCompleted: false })
            {
                ShowState(installed: false, installing: true);
                await _installing;
            }

            ShowState(BoreInstaller.IsInstalled(_paths, release), installing: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                                       or TaskCanceledException or JsonException or InvalidDataException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            ShowState(installed: false, installing: false);
            // Un acceso denegado al instalar suele ser el antivirus.
            Failure.Message = ex is UnauthorizedAccessException ? Strings.BoreBlocked : ex.Message;
            Failure.IsOpen = true;
        }
    }

    private static async Task DownloadAsync(AppPaths paths, BoreRelease release)
    {
        using var http = new HttpClient();
        await Task.Run(() => BoreInstaller.InstallAsync(paths, release, new Downloader(http), new NoProgress()));
    }

    private void ShowState(bool installed, bool installing)
    {
        NotInstalled.Visibility = Visible(!installed);
        InstallButton.Visibility = Visible(!installing);
        Progress.Visibility = Visible(installing);
        Progress.IsIndeterminate = installing;
        Installed.Visibility = Visible(installed);
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    // La descarga es pequeña: basta con la barra continua.
    private sealed class NoProgress : IDownloadProgress
    {
        public void AlreadyDownloaded()
        {
        }

        public void Started(long? totalBytes)
        {
        }

        public void Advanced(int bytes)
        {
        }
    }

    #region Connections

    private void Refresh()
    {
        List.ItemsSource = _tunnels.Tunnels.Select(tunnel => new TunnelRow(tunnel)).ToList();
        Empty.Visibility = Visible(_tunnels.Tunnels.Count == 0);
    }

    private async void OnNewClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConnectionDialog { XamlRoot = XamlRoot, RequestedTheme = ActualTheme };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary && dialog.Result is { } settings)
            Start(_tunnels.Add(settings));
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => Start(TunnelOf(sender));

    private void OnStopClick(object sender, RoutedEventArgs e) => TunnelOf(sender).Stop();

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (TunnelOf(sender).Address is { } address)
            Shell.Copy(address);
    }

    private void OnCopyFolderClick(object sender, RoutedEventArgs e)
    {
        // Tiene que existir para poder añadirla como excepción antes de instalar.
        Directory.CreateDirectory(_paths.BoreRoot);
        Shell.Copy(_paths.BoreRoot);
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        var row = (TunnelRow)((Button)sender).Tag;
        var answer = await new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = string.Format(Strings.DeleteTitle, row.Name),
            Content = Strings.DeleteConnectionMessage,
            PrimaryButtonText = Strings.Delete,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Close
        }.ShowAsync();

        if (answer == ContentDialogResult.Primary)
            _tunnels.Remove(row.Tunnel);
    }

    private void Start(BoreTunnel tunnel) =>
        tunnel.Start(BoreInstaller.ExecutablePath(_paths, VersionCatalog.LoadBore(_paths.CatalogFile)));

    private static BoreTunnel TunnelOf(object sender) => ((TunnelRow)((Button)sender).Tag).Tunnel;

    #endregion
}
