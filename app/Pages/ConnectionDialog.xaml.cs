using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App.Pages;

/// <summary>Los datos de una conexión nueva.</summary>
internal sealed partial class ConnectionDialog : ContentDialog
{
    public ConnectionDialog()
    {
        InitializeComponent();
        PublicPortBox.Minimum = BorePorts.Minimum;
        PublicPortBox.Maximum = BorePorts.Maximum;
    }

    /// <summary>Lo introducido, si se aceptó el diálogo.</summary>
    public TunnelSettings? Result { get; private set; }

    private void OnRandomClick(object sender, RoutedEventArgs e) => PublicPortBox.Value = BorePorts.Random();

    private void OnAddClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Sin puerto local no hay nada que abrir: el diálogo sigue abierto.
        if (double.IsNaN(LocalPortBox.Value))
        {
            args.Cancel = true;
            return;
        }

        int? publicPort = double.IsNaN(PublicPortBox.Value) ? null : (int)PublicPortBox.Value;
        Result = new TunnelSettings(AliasBox.Text.Trim(), (int)LocalPortBox.Value, publicPort);
    }
}
