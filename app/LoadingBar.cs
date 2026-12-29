using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace McServerManager.App;

/// <summary>Barra de carga que no se sale de su ancho: la de WinUI deja ver la animación fuera.</summary>
public sealed partial class LoadingBar : ProgressBar
{
    public LoadingBar() =>
        SizeChanged += (_, e) => Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
}
