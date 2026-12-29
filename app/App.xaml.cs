using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace McServerManager.App;

public partial class App : Application
{
    private const string SingleInstanceName = "McServerManager.SingleInstance";
    private const string ShowEventName = "McServerManager.Show";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showRequests;
    private MainWindow? _window;
    private TrayWindow? _tray;
    private TrayIconService? _trayIcon;
    private TunnelService? _tunnels;

    public App()
    {
        InitializeComponent();

        // App de bandeja: cerrar la ventana no la termina; solo "Exit".
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (_, e) => SessionLog.Write(LogLevel.Error, string.Format(Strings.LogUnhandled, e.Exception));
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _singleInstance = new Mutex(initiallyOwned: true, SingleInstanceName, out var isFirst);
        _showRequests = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        if (!isFirst)
        {
            // Ya está abierta: se le pide que se muestre.
            _showRequests.Set();
            Exit();
            return;
        }

        var ui = DispatcherQueue.GetForCurrentThread();
        var root = AppPaths.FindRoot(AppContext.BaseDirectory)
                   ?? throw new FileNotFoundException(Strings.CatalogNotFound);

        SessionLog.Directory = new AppPaths(root).LogsDirectory;

        // Antes que cualquier texto: aplica el idioma elegido.
        var settings = new SettingsService();
        SessionLog.Write(LogLevel.Info, Strings.LogApplicationStarted);
        var servers = new ServerService(ui, settings, root);

        _tunnels = new TunnelService();

        _window = new MainWindow(settings, servers, _tunnels);
        _window.ExitRequested += RequestExit;
        _tray = new TrayWindow(settings, servers);
        _tray.CreateRequested += () => _window.ShowCreate();
        _tray.OpenRequested += () => _window.ShowServers();
        _tray.ServerRequested += server => _window.ShowDetail(server);
        settings.Changed += () => UpdateTrayIcon(settings);
        UpdateTrayIcon(settings);

        ListenForShowRequests(ui);

        // Sin icono en la bandeja no habría forma de llegar a una app abierta en segundo plano.
        if (!settings.Current.TrayIcon || !Environment.GetCommandLineArgs().Contains(StartupService.BackgroundArgument))
            _window.ShowServers();
    }

    private void UpdateTrayIcon(SettingsService settings)
    {
        if (!settings.Current.TrayIcon)
        {
            _trayIcon?.Dispose();
            _trayIcon = null;
        }
        else if (_trayIcon is null)
        {
            _trayIcon = new TrayIconService(_tray!.Click, _tray!.DoubleClick, _window!.ShowServers, RequestExit);
        }
        else
        {
            _trayIcon.ApplyTexts();
        }
    }

    private void ListenForShowRequests(DispatcherQueue ui) =>
        ThreadPool.RegisterWaitForSingleObject(
            _showRequests!, (_, _) => ui.TryEnqueue(() => _window!.ShowServers()), null, Timeout.Infinite, executeOnlyOnce: false);

    private async void RequestExit()
    {
        if (!await _window!.ConfirmExitAsync())
            return;

        _trayIcon?.Dispose();
        _tunnels?.Dispose();
        Exit();
    }
}
