using McServerManager.Core;
using H.NotifyIcon;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace McServerManager.App.Services;

/// <summary>El icono de la bandeja: un clic para el panel, doble clic para la ventana y menú para abrir y salir.</summary>
internal sealed partial class TrayIconService : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly MenuFlyoutItem _open;
    private readonly MenuFlyoutItem _exit;

    public TrayIconService(Action click, Action doubleClick, Action open, Action exit)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(_open = new MenuFlyoutItem { Command = Command(open) });
        menu.Items.Add(_exit = new MenuFlyoutItem { Command = Command(exit) });

        _icon = new TaskbarIcon
        {
            Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico")),
            ContextMenuMode = ContextMenuMode.PopupMenu,
            ContextFlyout = menu,
            LeftClickCommand = Command(click),
            DoubleClickCommand = Command(doubleClick),
            NoLeftClickDelay = true
        };
        ApplyTexts();
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    /// <summary>Vuelve a poner los textos, en el idioma actual.</summary>
    public void ApplyTexts()
    {
        _open.Text = Strings.Open;
        _exit.Text = Strings.Exit;
        _icon.ToolTipText = Strings.AppName;
    }

    public void Dispose() => _icon.Dispose();

    // En el menú nativo solo funcionan los comandos, no el evento Click.
    private static XamlUICommand Command(Action action)
    {
        var command = new XamlUICommand();
        command.ExecuteRequested += (_, _) => action();
        return command;
    }
}
