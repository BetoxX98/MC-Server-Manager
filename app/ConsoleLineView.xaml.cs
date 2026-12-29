using McServerManager.Core;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App;

/// <summary>Una línea de la consola, coloreada según su tipo.</summary>
public sealed partial class ConsoleLineView : UserControl
{
    public ConsoleLineView() => InitializeComponent();

    public string Text
    {
        get;
        set
        {
            field = value;
            var line = ConsoleLine.Parse(value);

            Time.Text = line.Time.Length > 0 ? line.Time + " " : "";

            var tag = line.Tag.Length > 0 ? line.Tag + " " : "";
            InfoTag.Text = line.Level == ConsoleLevel.Info ? tag : "";
            WarningTag.Text = line.Level == ConsoleLevel.Warning ? tag : "";
            ErrorTag.Text = line.Level == ConsoleLevel.Error ? tag : "";

            // La lista reutiliza los controles: hay que vaciar también los que no tocan.
            string For(ConsoleMessage kind) => line.Kind == kind ? line.Message : "";
            Normal.Text = For(ConsoleMessage.Normal);
            Warning.Text = For(ConsoleMessage.Warning);
            Error.Text = For(ConsoleMessage.Error);
            Ready.Text = For(ConsoleMessage.Ready);
            Player.Text = For(ConsoleMessage.Player);
            Detail.Text = For(ConsoleMessage.Detail);
        }
    } = "";
}
