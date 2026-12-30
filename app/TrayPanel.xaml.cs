using McServerManager.Core;
using McServerManager.App.Pages;
using McServerManager.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;

namespace McServerManager.App;

/// <summary>El servidor encendido o, si no hay ninguno, la lista para encender uno.</summary>
internal sealed partial class TrayPanel : UserControl
{
    // A partir de aquí la lista se desplaza.
    private const int VisibleRows = 3;

    private readonly ServerService _servers;

    public TrayPanel(ServerService servers)
    {
        _servers = servers;
        InitializeComponent();
        servers.Changed += Refresh;
    }

    public event Action? CreateRequested;

    public event Action? OpenRequested;

    public event Action<ServerEntry>? ServerRequested;

    /// <summary>Ha cambiado lo que se ve: hay que ajustar el tamaño.</summary>
    public event Action? ContentChanged;

    /// <summary>El panel se va a sustituir: deja de escuchar.</summary>
    public void Detach() => _servers.Changed -= Refresh;

    public void Refresh()
    {
        var active = _servers.Running;
        var rows = _servers.Find()
            .Where(server => active is null || server == active)
            .Select(server => new ServerRow(_servers, server))
            .ToList();

        Heading.Text = active is null ? Strings.StartAServer : Strings.ActiveServer;
        Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Error.Visibility = Visibility.Collapsed;
        // Con un servidor encendido, desde el panel solo se llega a él.
        Footer.Visibility = active is null ? Visibility.Visible : Visibility.Collapsed;
        List.ItemsSource = rows;
        ContentChanged?.Invoke();
    }

    /// <summary>El alto que pide el panel con ese ancho, con un máximo de filas a la vista.</summary>
    public double HeightFor(double width)
    {
        UpdateLayout();

        if (List.ContainerFromIndex(0) is FrameworkElement { ActualHeight: > 0 } row)
        {
            var error = Error.Visibility == Visibility.Visible ? Error.ActualHeight + Error.Margin.Top + Error.Margin.Bottom : 0;
            Rows.MaxHeight = (row.ActualHeight * VisibleRows) + error + Rows.Padding.Bottom;
        }

        Measure(new Size(width, double.PositiveInfinity));
        return DesiredSize.Height;
    }

    private void OnRowsLayoutUpdated(object? sender, object e)
    {
        RowsBar.Maximum = Rows.ScrollableHeight;
        RowsBar.ViewportSize = Rows.ViewportHeight;
        RowsBar.LargeChange = Rows.ViewportHeight;
        RowsBar.Value = Rows.VerticalOffset;
        RowsBar.Visibility = Rows.ScrollableHeight >= 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnBarScroll(object sender, ScrollEventArgs e) => Rows.ChangeView(null, e.NewValue, null, disableAnimation: true);

    private static ServerRow RowOf(object sender) => (ServerRow)((Button)sender).Tag;

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_servers.Start(RowOf(sender).Entry) is { } error)
        {
            Error.Text = error;
            Error.Visibility = Visibility.Visible;
            ContentChanged?.Invoke();
        }
    }

    private async void OnStopClick(object sender, RoutedEventArgs e)
    {
        if (await _servers.StopAsync(RowOf(sender).Entry) is { } error)
        {
            Error.Text = error;
            Error.Visibility = Visibility.Visible;
            ContentChanged?.Invoke();
        }
    }

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (await Shell.CopyAddressAsync(_servers.DirectoryOf(RowOf(sender).Entry)) is { } error)
        {
            Error.Text = error;
            Error.Visibility = Visibility.Visible;
            ContentChanged?.Invoke();
        }
    }

    private void OnServerClick(object sender, RoutedEventArgs e) => ServerRequested?.Invoke(RowOf(sender).Entry);

    private void OnCreateClick(object sender, RoutedEventArgs e) => CreateRequested?.Invoke();

    private void OnOpenClick(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();
}
