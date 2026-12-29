using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace McServerManager.App.Pages;

/// <summary>La imagen del servidor: se cambia sustituyendo el fichero en su carpeta.</summary>
internal sealed partial class ServerIconCard : StackPanel
{
    private readonly Image _preview = new() { Width = PreviewSize, Height = PreviewSize };
    private readonly FontIcon _placeholder = new() { Glyph = "\uE91B", FontSize = 24, Opacity = 0.5 };
    private string _directory = "";

    private const int PreviewSize = 48;

    public ServerIconCard()
    {
        Spacing = 8;

        var frame = new Grid { Width = PreviewSize, Height = PreviewSize, VerticalAlignment = VerticalAlignment.Top };
        frame.Children.Add(_placeholder);
        frame.Children.Add(_preview);

        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock { Text = ServerIcon.FileName });
        texts.Children.Add(new TextBlock
        {
            Text = Strings.ServerImageHint,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"]
        });

        var top = new Grid { ColumnSpacing = 12 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(texts, 1);
        top.Children.Add(frame);
        top.Children.Add(texts);
        Children.Add(top);

        var open = new Button { Content = Strings.OpenFolder };
        AutomationProperties.SetName(open, Strings.OpenFolder);
        open.Click += (_, _) => Shell.OpenFolder(_directory);
        Children.Add(open);
    }

    /// <param name="directory">La carpeta del servidor.</param>
    public async void Load(string directory)
    {
        _directory = directory;

        BitmapImage? image = null;

        try
        {
            // Se lee a memoria para no dejar el fichero bloqueado mientras se sustituye.
            if (ServerIcon.Read(directory) is { } png)
            {
                image = new BitmapImage();
                await image.SetSourceAsync(new MemoryStream(png).AsRandomAccessStream());
            }
        }
        // El fichero lo pone el usuario: puede no ser una imagen.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            image = null;
        }

        _preview.Source = image;
        _placeholder.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
    }
}
