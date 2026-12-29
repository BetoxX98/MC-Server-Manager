using McServerManager.App.Interop;
using System.Numerics;
using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace McServerManager.App;

/// <summary>El panel acrílico que se abre sobre la bandeja. Se crea una vez y se muestra y oculta.</summary>
internal sealed partial class TrayWindow : Window
{
    private const double WidthDip = 380;
    // La separación con los bordes y con la barra de tareas, como los paneles de Windows.
    private const double MarginDip = 12;

    // Al pulsar el icono con el panel abierto, primero pierde el foco (se cierra) y luego llega el clic.
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(300);

    private readonly SettingsService _settings;
    private readonly ServerService _servers;
    private TrayPanel _panel;
    private AppLanguage _language;
    private readonly DispatcherQueueTimer _singleClick;
    private readonly TimeSpan _doubleClickTime = TimeSpan.FromMilliseconds(NativeMethods.GetDoubleClickTime());
    private DateTimeOffset _doubleClickedAt;
    private NativeMethods.Point _anchor;
    private DateTimeOffset _hiddenAt;
    private bool _open;

    public TrayWindow(SettingsService settings, ServerService servers)
    {
        _settings = settings;
        _servers = servers;
        _language = settings.Current.Language;
        settings.Changed += OnSettingsChanged;

        // Un clic solo abre el panel cuando ya no puede ser el primero de un doble clic.
        _singleClick = DispatcherQueue.CreateTimer();
        _singleClick.Interval = _doubleClickTime;
        _singleClick.IsRepeating = false;
        _singleClick.Tick += (_, _) => Open();
        _panel = CreatePanel();

        SystemBackdrop = new DesktopAcrylicBackdrop();
        Content = _panel;

        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        AppWindow.IsShownInSwitchers = false;

        // Alt+F4 solo lo oculta.
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            Hide();
        };
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
                Hide();
        };
    }

    public event Action? CreateRequested;

    public event Action? OpenRequested;

    public event Action<ServerEntry>? ServerRequested;

    public void Click()
    {
        // El doble clic termina con otro clic, que no cuenta.
        if (DateTimeOffset.Now - _doubleClickedAt < _doubleClickTime)
            return;

        if (_open)
        {
            Hide();
            return;
        }

        // Este mismo clic acaba de cerrarlo al quitarle el foco.
        if (DateTimeOffset.Now - _hiddenAt < ReopenGuard)
            return;

        NativeMethods.GetCursorPos(out _anchor);
        _singleClick.Stop();
        _singleClick.Start();
    }

    public void DoubleClick()
    {
        _singleClick.Stop();
        _doubleClickedAt = DateTimeOffset.Now;
        Hide();
        OpenRequested?.Invoke();
    }

    private TrayPanel CreatePanel()
    {
        var panel = new TrayPanel(_servers);
        panel.CreateRequested += () => { Hide(); CreateRequested?.Invoke(); };
        panel.OpenRequested += () => { Hide(); OpenRequested?.Invoke(); };
        panel.ServerRequested += server => { Hide(); ServerRequested?.Invoke(server); };
        panel.ContentChanged += () => { if (_open) DispatcherQueue.TryEnqueue(Place); };
        return panel;
    }

    private void OnSettingsChanged()
    {
        if (!_settings.Current.TrayIcon)
        {
            _singleClick.Stop();
            Hide();
        }

        if (_settings.Current.Language == _language)
            return;

        // Con otro idioma, el panel se crea de nuevo.
        _language = _settings.Current.Language;
        _panel.Detach();
        _panel = CreatePanel();
        Content = _panel;
    }

    private void Open()
    {
        _panel.RequestedTheme = _settings.ElementTheme;
        _panel.Refresh();
        _open = true;
        Place();
        AppWindow.Show();
        Activate();
        BringAboveEverything();
        PlayEntrance();
        DispatcherQueue.TryEnqueue(Place);
    }

    // "Siempre visible" no sobrevive a ocultar y mostrar: sin esto puede abrirse detrás de otras ventanas.
    private void BringAboveEverything()
    {
        var handle = WindowNative.GetWindowHandle(this);
        NativeMethods.SetTopmost(handle);

        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.IsAlwaysOnTop = false;
        presenter.IsAlwaysOnTop = true;

        AppWindow.MoveInZOrderAtTop();
        NativeMethods.SetForegroundWindow(handle);
    }

    /// <summary>Entra subiendo un poco, con fundido.</summary>
    private void PlayEntrance()
    {
        var visual = ElementCompositionPreview.GetElementVisual(_panel);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));

        var slide = compositor.CreateVector3KeyFrameAnimation();
        slide.InsertKeyFrame(0f, new Vector3(0f, 16f, 0f));
        slide.InsertKeyFrame(1f, Vector3.Zero, easing);
        slide.Duration = TimeSpan.FromMilliseconds(200);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = TimeSpan.FromMilliseconds(160);

        visual.StartAnimation("Offset", slide);
        visual.StartAnimation("Opacity", fade);
    }

    private void Hide()
    {
        if (!_open)
            return;

        _open = false;
        _hiddenAt = DateTimeOffset.Now;
        AppWindow.Hide();
    }

    /// <summary>Ajusta el alto al contenido y lo coloca siempre por encima del ratón.</summary>
    private void Place()
    {
        var display = DisplayArea.GetFromPoint(new PointInt32(_anchor.X, _anchor.Y), DisplayAreaFallback.Nearest);
        var work = display.WorkArea;
        var scale = NativeMethods.ScaleAt(_anchor);
        var margin = (int)(MarginDip * scale);

        // El tamaño de la ventana incluye su borde: sin sumarlo, al contenido le faltan unos píxeles.
        var frame = new SizeInt32(
            AppWindow.Size.Width - AppWindow.ClientSize.Width, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        var width = (int)(WidthDip * scale);
        var content = _panel.HeightFor((width - frame.Width) / scale);
        var height = Math.Min((int)Math.Ceiling(content * scale) + frame.Height, (int)(work.Height * 0.7));
        var x = Math.Clamp(_anchor.X - (width / 2), work.X + margin, work.X + work.Width - width - margin);
        // El borde inferior queda sobre el ratón, o sobre la barra de tareas si el ratón está en ella.
        var bottom = Math.Min(_anchor.Y, FloorOf(display)) - margin;
        var y = Math.Max(work.Y + margin, bottom - height);

        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    /// <summary>Hasta dónde se puede bajar en ese monitor sin pisar la barra de tareas.</summary>
    private static int FloorOf(DisplayArea display)
    {
        var floor = display.WorkArea.Y + display.WorkArea.Height;

        if (NativeMethods.BottomTaskbar() is not { } taskbar)
            return floor;

        // Solo cuenta su alto: si está escondida, su posición queda fuera de la pantalla.
        var screen = display.OuterBounds;
        var isHere = taskbar.Left < screen.X + screen.Width && taskbar.Right > screen.X;

        return isHere ? Math.Min(floor, screen.Y + screen.Height - (taskbar.Bottom - taskbar.Top)) : floor;
    }
}
