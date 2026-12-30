using McServerManager.App.Pages;
using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace McServerManager.App;

/// <summary>Cómo se puede comportar la ventana según la página.</summary>
internal enum WindowMode
{
    /// <summary>Tamaño fijo.</summary>
    Compact,

    /// <summary>Apaisada, ampliable y maximizable.</summary>
    Wide
}

/// <summary>Barra de título, cabecera con botón atrás y la página actual.</summary>
internal sealed partial class MainView : UserControl
{
    private readonly SettingsService _settings;
    private readonly ServerService _servers;
    private readonly nint _window;
    private IPage? _current;
    private CreatePage? _create;
    private bool _showingDialog;

    public MainView(SettingsService settings, ServerService servers, nint window)
    {
        _settings = settings;
        _servers = servers;
        _window = window;
        InitializeComponent();
        ShowServers();
    }

    public UIElement TitleBarElement => TitleBar;

    /// <summary>Cambia de página, con el modo de ventana que le corresponde.</summary>
    public event Action<WindowMode>? PageChanged;

    /// <summary>Se ha pedido salir desde los ajustes.</summary>
    public event Action? ExitRequested;

    #region Navigation

    public void ShowServers()
    {
        var page = new ServersPage(_servers);
        page.CreateRequested += ShowCreate;
        page.SettingsRequested += ShowSettings;
        page.ServerRequested += ShowDetail;
        Navigate(page, forward: false);
    }

    public void ShowCreate()
    {
        // Con una creación en marcha se vuelve a la misma página, con su progreso.
        if (!_servers.IsCreating || _create is null)
        {
            _create = new CreatePage(_servers);
            _create.Finished += ShowServers;
            _create.Started += ShowDetail;
        }

        Navigate(_create, forward: true);
    }

    public void ShowSettings()
    {
        var page = new SettingsPage(_settings, _servers, _window);
        page.ExitRequested += () => ExitRequested?.Invoke();
        Navigate(page, forward: true);
    }

    public void ShowDetail(ServerEntry server) => Navigate(new DetailPage(_servers, server), forward: true);

    private void Navigate(IPage page, bool forward)
    {
        _current?.Hide();
        _current = page;

        Heading.Text = page.Title;
        BackButton.Visibility = page is ServersPage ? Visibility.Collapsed : Visibility.Visible;
        PageContent.Content = page;
        page.Show();

        // El detalle, por la consola, aprovecha una ventana mayor; el resumen de la creación pide alto.
        var mode = page switch
        {
            DetailPage => WindowMode.Wide,
            _ => WindowMode.Compact
        };
        Header.MaxWidth = mode == WindowMode.Wide ? double.PositiveInfinity : 560;
        PageChanged?.Invoke(mode);
        ViewTransition.SlideIn(PageContent, forward);
    }

    /// <summary>Deja solo la barra de título, mientras la ventana cambia de tamaño.</summary>
    public void HideContent() => Header.Visibility = PageContent.Visibility = Visibility.Collapsed;

    public void RevealContent()
    {
        if (PageContent.Visibility == Visibility.Visible)
            return;

        Header.Visibility = PageContent.Visibility = Visibility.Visible;
        ViewTransition.SlideIn(PageContent, forward: false);
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => ShowServers();

    private void OnBackKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_current is not ServersPage && !_showingDialog)
        {
            ShowServers();
            args.Handled = true;
        }
    }

    #endregion

    /// <summary>La vista se va a sustituir: la página actual deja de escuchar.</summary>
    public void Close() => _current?.Hide();

    public void OnWindowActivated() => (_current as CreatePage)?.OnWindowActivated();

    #region Dialogs

    public Task ShowMessageAsync(string title, string message) =>
        ShowDialogAsync(new ContentDialog { Title = title, Content = message, CloseButtonText = Strings.Ok });

    /// <summary>Muestra un diálogo con el tema de la vista. Solo puede haber uno a la vez.</summary>
    public async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        if (_showingDialog)
            return ContentDialogResult.None;

        _showingDialog = true;

        try
        {
            // La primera vez que se muestra la ventana, la vista aún no está cargada.
            if (!IsLoaded)
            {
                var loaded = new TaskCompletionSource();
                Loaded += (_, _) => loaded.TrySetResult();
                await loaded.Task;
            }

            dialog.XamlRoot = XamlRoot;
            dialog.RequestedTheme = ActualTheme;
            return await dialog.ShowAsync();
        }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            // Ya había otro diálogo abierto en una página.
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return ContentDialogResult.None;
        }
        finally
        {
            _showingDialog = false;
        }
    }

    #endregion
}
