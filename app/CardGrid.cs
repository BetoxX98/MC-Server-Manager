using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace McServerManager.App;

/// <summary>
/// Reparte las tarjetas en las columnas que quepan, todas del mismo ancho: una sola en una ventana
/// estrecha y varias en una apaisada.
/// </summary>
public sealed partial class CardGrid : Panel
{
    private const double Gap = 4;

    public double MinColumnWidth { get; set; } = 260;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth : availableSize.Width;
        var (columns, column) = Columns(width);

        foreach (var child in Children)
            child.Measure(new Size(column, double.PositiveInfinity));

        var height = Rows(columns).Sum(row => row.Height + Gap);
        return new Size(width, Math.Max(0, height - Gap));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, column) = Columns(finalSize.Width);
        var y = 0.0;

        foreach (var (cards, height) in Rows(columns))
        {
            for (var i = 0; i < cards.Length; i++)
                cards[i].Arrange(new Rect(i * (column + Gap), y, column, height));

            y += height + Gap;
        }

        return finalSize;
    }

    private (int Count, double Width) Columns(double width)
    {
        var count = Math.Max(1, (int)((width + Gap) / (MinColumnWidth + Gap)));
        return (count, Math.Max(0, (width - (Gap * (count - 1))) / count));
    }

    private IEnumerable<(UIElement[] Cards, double Height)> Rows(int columns) => Children
        .Where(child => child.Visibility == Visibility.Visible)
        .Chunk(columns)
        .Select(cards => (cards, cards.Max(card => card.DesiredSize.Height)));
}
