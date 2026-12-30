using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace McServerManager.App.Pages;

/// <summary>
/// La silueta de la configuración mientras se montan sus tarjetas, con las medidas de
/// <see cref="PropertiesView"/> y lo primero que se ve: el filtro y la sección General.
/// </summary>
internal sealed partial class PropertiesSkeleton : StackPanel
{
    // Las tarjetas de General después de la imagen: true si es un interruptor, false si es un texto.
    private static readonly bool[] Switches =
        [true, true, true, true, false, true, true, false, false, true, false, false, true];

    public PropertiesSkeleton()
    {
        // El mismo hueco a la derecha que el contenido, para la barra de desplazamiento.
        Margin = new Thickness(0, 0, 16, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        bar.Children.Add(Block(280, 32));
        bar.Children.Add(Block(180, 32));
        Children.Add(bar);

        Children.Add(SectionHeader());
        Children.Add(new Border
        {
            Style = (Style)Application.Current.Resources["DividerStyle"],
            Margin = new Thickness(0, 0, 0, 8)
        });

        var cards = new CardGrid();
        cards.Children.Add(IconCard());

        foreach (var isSwitch in Switches)
            cards.Children.Add(PropertyCard(isSwitch));

        Children.Add(cards);
        Loaded += (_, _) => Pulse();
    }

    // Icono, nombre y el botón de plegar.
    private static Grid SectionHeader()
    {
        var header = new Grid { Margin = new Thickness(8, 16, 0, 2), ColumnSpacing = 8, Height = 32 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new FontIcon { Glyph = "\uE713", FontSize = 16, Opacity = 0.7 });

        var title = new TextBlock
        {
            Text = Strings.CategoryGeneral.ToUpperInvariant(),
            VerticalAlignment = VerticalAlignment.Center,
            CharacterSpacing = 60,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Opacity = 0.7
        };
        Grid.SetColumn(title, 1);
        header.Children.Add(title);

        var toggle = Block(12, 6);
        toggle.Margin = new Thickness(0, 0, 14, 0);
        Grid.SetColumn(toggle, 2);
        header.Children.Add(toggle);
        return header;
    }

    // La imagen, el nombre del fichero con su explicación y el botón de abrir la carpeta.
    private static Border IconCard()
    {
        var texts = new StackPanel { Spacing = 7, Margin = new Thickness(0, 3, 0, 0) };
        texts.Children.Add(Block(110, 12));
        texts.Children.Add(Block(160, 10));
        texts.Children.Add(Block(90, 10));

        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        top.Children.Add(Block(48, 48));
        top.Children.Add(texts);

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(top);
        content.Children.Add(Block(105, 32));
        return Card(content);
    }

    // El nombre, el botón que lo explica y, debajo, el interruptor o la caja de texto.
    private static Border PropertyCard(bool isSwitch)
    {
        var header = new Grid { Height = 24 };
        header.Children.Add(Block(130, 12));
        var help = Block(14, 14, radius: 7);
        help.HorizontalAlignment = HorizontalAlignment.Right;
        help.Margin = new Thickness(0, 0, 9, 0);
        header.Children.Add(help);

        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(header);

        if (isSwitch)
        {
            var toggle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Height = 40 };
            toggle.Children.Add(Block(40, 20, radius: 10));
            toggle.Children.Add(Block(20, 12));
            content.Children.Add(toggle);
        }
        else
        {
            var box = Block(double.NaN, 32);
            box.HorizontalAlignment = HorizontalAlignment.Stretch;
            content.Children.Add(box);
        }

        return Card(content);
    }

    private static Border Card(UIElement content) =>
        new() { Style = (Style)Application.Current.Resources["CardStyle"], Child = content };

    private static Border Block(double width, double height, double radius = 4) => new()
    {
        Style = (Style)Application.Current.Resources["SkeletonStyle"],
        Width = width,
        Height = height,
        CornerRadius = new CornerRadius(radius),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center
    };

    // La animación la mueve el compositor: sigue aunque la interfaz esté ocupada creando tarjetas.
    private void Pulse()
    {
        var visual = ElementCompositionPreview.GetElementVisual(this);
        var pulse = visual.Compositor.CreateScalarKeyFrameAnimation();
        pulse.InsertKeyFrame(0f, 1f);
        pulse.InsertKeyFrame(0.5f, 0.55f);
        pulse.InsertKeyFrame(1f, 1f);
        pulse.Duration = TimeSpan.FromMilliseconds(1200);
        pulse.IterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior.Forever;

        visual.StartAnimation("Opacity", pulse);
    }
}
