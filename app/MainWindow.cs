using McServerManager.Core;
using McServerManager.App.Interop;
using McServerManager.App.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace McServerManager.App;

/// <summary>La ventana principal: Mica, barra de título y tema. El contenido es <see cref="MainView"/>.</summary>
internal sealed partial class MainWindow : Window
{
    // Fijo en las páginas; más alto al crear, con el alto ajustable; y apaisado (16:9) en el detalle
    // de un servidor, donde es su mínimo y deja agrandarla o maximizarla.
    private static readonly (double Width, double Height) Compact = (640, 640);
    private static readonly (double Width, double Height) Tall = (640, 800);
    private static readonly (double Width, double Height) Wide = (1280, 720);

    private readonly SettingsService _settings;
    private readonly ServerService _servers;
    private readonly TunnelService _tunnels;
    private MainView _view;
    private AppLanguage _language;
    private bool _placed;
    private WindowMode _mode;
    private bool _exitAsked;

    public MainWindow(SettingsService settings, ServerService servers, TunnelService tunnels)
    {
        _settings = settings;
        _servers = servers;
        _tunnels = tunnels;
        _view = CreateView();
        _language = settings.Current.Language;

        Title = Strings.AppName;
        SystemBackdrop = new MicaBackdrop();
        Content = _view;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(_view.TitleBarElement);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));

        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated)
                _view.OnWindowActivated();
        };
        SetMode(WindowMode.Compact);

        // Con icono en la bandeja, cerrar solo oculta; sin él, es salir.
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;

            if (_settings.Current.TrayIcon)
                AppWindow.Hide();
            else
                ExitRequested?.Invoke();
        };

        settings.Changed += OnSettingsChanged;
        ApplyTheme();
    }

    public event Action? ExitRequested;

    public void ShowServers()
    {
        _view.ShowServers();
        BringToFront();
    }

    public void ShowCreate()
    {
        _view.ShowCreate();
        BringToFront();
    }

    public void ShowDetail(ServerEntry server)
    {
        _view.ShowDetail(server);
        BringToFront();
    }

    /// <summary>
    /// True si se puede salir. Con un servidor encendido pregunta si pararlo antes; con uno
    /// creándose, avisa y no sale.
    /// </summary>
    public async Task<bool> ConfirmExitAsync()
    {
        if (_exitAsked)
            return false;

        _exitAsked = true;

        try
        {
            if (_servers.IsCreating)
            {
                BringToFront();
                await _view.ShowMessageAsync(Strings.CantExitTitle, Strings.CantExitCreating);
                return false;
            }

            if (_servers.Active is not { } process || _servers.ConsoleOwner is not { } server)
                return true;

            BringToFront();
            var answer = await _view.ShowDialogAsync(new ContentDialog
            {
                Title = Strings.StillRunningTitle,
                Content = string.Format(Strings.StillRunningMessage, server.Name),
                PrimaryButtonText = Strings.StopAndExit,
                CloseButtonText = Strings.Cancel,
                DefaultButton = ContentDialogButton.Primary
            });

            if (answer != ContentDialogResult.Primary)
                return false;

            process.Stop();
            await process.Exited;
            return true;
        }
        finally
        {
            _exitAsked = false;
        }
    }

    private void BringToFront()
    {
        if (!_placed)
        {
            _placed = true;
            PlaceCentered();
        }

        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();

        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(WindowNative.GetWindowHandle(this));
    }

    private MainView CreateView()
    {
        var view = new MainView(_settings, _servers, _tunnels, WindowNative.GetWindowHandle(this));
        view.PageChanged += SetMode;
        return view;
    }

    private void OnSettingsChanged()
    {
        ApplyTheme();

        if (_settings.Current.Language == _language)
            return;

        _language = _settings.Current.Language;

        // El cambio llega desde la propia página de ajustes: se sustituye cuando haya terminado.
        DispatcherQueue.TryEnqueue(Reload);
    }

    /// <summary>Los textos se leen al crear cada vista: con otro idioma se crean de nuevo.</summary>
    private void Reload()
    {
        _view.Close();
        _view = CreateView();
        Content = _view;
        SetTitleBar(_view.TitleBarElement);
        Title = Strings.AppName;
        ApplyTheme();
        _view.ShowSettings();
    }

    private void ApplyTheme()
    {
        _view.RequestedTheme = _settings.ElementTheme;
        AppWindow.TitleBar.PreferredTheme = _settings.TitleBarTheme;
    }

    private void SetMode(WindowMode mode)
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter || mode == _mode && _placed)
            return;

        _mode = mode;

        // Minimizada no admite otro tamaño (al restaurarse recuperaba el anterior), y solo el
        // apaisado puede seguir maximizado.
        if (presenter.State == OverlappedPresenterState.Minimized
            || mode != WindowMode.Wide && presenter.State == OverlappedPresenterState.Maximized)
        {
            presenter.Restore();
        }

        presenter.IsResizable = mode != WindowMode.Compact;
        presenter.IsMaximizable = mode == WindowMode.Wide;

        if (_placed && presenter.State != OverlappedPresenterState.Maximized)
            Resize();
    }

    /// <summary>
    /// El tamaño de partida del modo actual en píxeles físicos. Si no cabe en la pantalla, el
    /// apaisado se reduce sin perder la proporción y los demás solo recortan lo que sobra.
    /// </summary>
    private SizeInt32 SizeFor(double scale, RectInt32 work)
    {
        var (width, height) = _mode switch
        {
            WindowMode.Wide => Wide,
            WindowMode.Tall => Tall,
            _ => Compact
        };

        if (_mode == WindowMode.Wide)
        {
            var fit = Math.Min(1, Math.Min(work.Width / (width * scale), work.Height / (height * scale)));
            return new SizeInt32((int)(width * scale * fit), (int)(height * scale * fit));
        }

        return new SizeInt32(
            Math.Min((int)(width * scale), work.Width), Math.Min((int)(height * scale), work.Height));
    }

    private void SetLimits(SizeInt32 size, double scale)
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter)
            return;

        // Primero se quita el máximo anterior, para que no choque con el nuevo mínimo.
        presenter.PreferredMaximumWidth = null;
        presenter.PreferredMinimumWidth = size.Width;
        presenter.PreferredMinimumHeight = _mode == WindowMode.Tall
            ? Math.Min((int)(Compact.Height * scale), size.Height)
            : size.Height;

        // Al crear solo se ajusta el alto.
        if (_mode == WindowMode.Tall)
            presenter.PreferredMaximumWidth = size.Width;
    }

    /// <summary>Cambia al tamaño del modo actual, sin mover el centro más de lo necesario.</summary>
    private void Resize()
    {
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var scale = NativeMethods.ScaleOf(WindowNative.GetWindowHandle(this));
        var size = SizeFor(scale, work);
        var x = AppWindow.Position.X + ((AppWindow.Size.Width - size.Width) / 2);
        var y = AppWindow.Position.Y + ((AppWindow.Size.Height - size.Height) / 2);

        SetLimits(size, scale);
        AppWindow.MoveAndResize(new RectInt32(
            Math.Clamp(x, work.X, work.X + work.Width - size.Width),
            Math.Clamp(y, work.Y, work.Y + work.Height - size.Height),
            size.Width,
            size.Height));
    }

    /// <summary>En el centro del monitor donde está el ratón.</summary>
    private void PlaceCentered()
    {
        NativeMethods.GetCursorPos(out var cursor);
        var work = DisplayArea.GetFromPoint(new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest).WorkArea;
        var scale = NativeMethods.ScaleAt(cursor);
        var size = SizeFor(scale, work);

        SetLimits(size, scale);
        AppWindow.MoveAndResize(new RectInt32(
            work.X + ((work.Width - size.Width) / 2), work.Y + ((work.Height - size.Height) / 2), size.Width, size.Height));
    }
}
