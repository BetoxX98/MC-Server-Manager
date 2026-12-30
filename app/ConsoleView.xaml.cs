using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Text.RegularExpressions;
using McServerManager.App.Pages;
using McServerManager.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace McServerManager.App;

/// <summary>La consola: las líneas coloreadas según su tipo, seleccionables y con botón para copiarlas.</summary>
public sealed partial class ConsoleView : UserControl
{
    private const string CopyGlyph = "\uE8C8";
    private const string CopiedGlyph = "\uE73E";

    // Lo que dura la marca de "copiado" antes de volver al icono de copiar.
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _copied;

    // Se sigue a la última línea mientras no se suba a mirar las anteriores.
    private bool _follow = true;

    // Lo que ocupa cada línea en el documento, sin contar el salto que la separa de la anterior.
    private readonly List<int> _lengths = [];
    private int _end;
    private ScrollViewer? _scroller;

    public ConsoleView()
    {
        InitializeComponent();
        ToolTipService.SetToolTip(CopyButton, Strings.CopyConsole);
        AutomationProperties.SetName(CopyButton, Strings.CopyConsole);

        _copied = DispatcherQueue.CreateTimer();
        _copied.Interval = TimeSpan.FromSeconds(2);
        _copied.IsRepeating = false;
        _copied.Tick += (_, _) => CopyIcon.Glyph = CopyGlyph;

        // Con otro tema, las líneas se vuelven a pintar con sus colores.
        ActualThemeChanged += (_, _) => DispatcherQueue.TryEnqueue(Render);
    }

    /// <summary>Las líneas que se muestran, o null para dejar de escucharlas.</summary>
    public ObservableCollection<string>? Lines
    {
        get;
        set
        {
            if (field is not null)
                field.CollectionChanged -= OnLinesChanged;

            field = value;

            if (value is not null)
                value.CollectionChanged += OnLinesChanged;

            _follow = true;
            Render();
        }
    }

    private void Render() => Edit(() =>
    {
        Output.Document.SetText(TextSetOptions.None, "");
        _lengths.Clear();
        _end = 0;

        foreach (var line in Lines ?? [])
            Append(line);
    });

    // La consola solo añade al final, quita la más antigua o se vacía.
    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            Edit(() => Append((string)e.NewItems![0]!));
        else if (e.Action == NotifyCollectionChangedAction.Remove)
            Edit(() => Remove(e.OldStartingIndex));
        else
            Render();
    }

    // El documento no se puede tocar mientras es de solo lectura, ni siquiera desde el código.
    private void Edit(Action change)
    {
        Output.Document.UndoLimit = 0;
        Output.IsReadOnly = false;
        Output.Document.BatchDisplayUpdates();
        change();
        Output.Document.ApplyDisplayUpdates();
        Output.IsReadOnly = true;
        CopyButton.Visibility = _lengths.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Remove(int index)
    {
        var start = _lengths.Take(index).Sum() + index;
        var length = _lengths[index] + (_lengths.Count > 1 ? 1 : 0);
        // Con la línea se va su salto: el de detrás, o el de delante si era la última.
        if (index == _lengths.Count - 1 && index > 0)
            start--;

        Output.Document.GetRange(start, start + length).Text = "";
        _lengths.RemoveAt(index);
        _end -= length;
    }

    private void Append(string text)
    {
        var line = ConsoleLine.Parse(text);

        if (_lengths.Count > 0)
        {
            Output.Document.GetRange(_end, _end).Text = "\r";
            _end++;
        }

        var start = _end;

        void Add(string part, TextBlock color, bool bold = false)
        {
            if (part.Length == 0)
                return;

            var range = Output.Document.GetRange(_end, _end);
            range.Text = part;
            range.CharacterFormat.ForegroundColor = Opaque(((SolidColorBrush)color.Foreground).Color);
            range.CharacterFormat.Bold = bold ? FormatEffect.On : FormatEffect.Off;
            // En puntos: los mismos 3 píxeles de separación entre líneas.
            range.ParagraphFormat.SpaceAfter = 2.25f;
            _end = range.EndPosition;
        }

        Fill(line, text, Add);
        _lengths.Add(_end - start);
    }

    // El documento ignora la transparencia de los colores del tema: se mezclan con el fondo.
    private Color Opaque(Color color)
    {
        var back = ActualTheme == ElementTheme.Light ? 251 : 43;
        byte Mix(byte value) => (byte)((value * color.A + back * (255 - color.A)) / 255);
        return Color.FromArgb(255, Mix(color.R), Mix(color.G), Mix(color.B));
    }

    private void Fill(ConsoleLine line, string text, Action<string, TextBlock, bool> add)
    {
        void Add(string part, TextBlock color, bool bold = false) => add(part, color, bold);

        // La preparación del primer arranque no lleva hora ni nivel: se distingue la acción, lo que
        // se prepara y, más apagado, de dónde a dónde.
        if (line.Time.Length == 0 && SetupLine().Match(text) is { Success: true } setup)
        {
            Add(setup.Groups["action"].Value, SetupColor);
            Add(setup.Groups["target"].Value, NormalColor);
            Add(setup.Groups["rest"].Value, DetailColor);
            return;
        }

        // Los avisos de Java tampoco llevan hora ni nivel.
        if (line.Time.Length == 0 && text.StartsWith("WARNING", StringComparison.Ordinal))
        {
            Add("WARNING", WarningColor);
            Add(text["WARNING".Length..], DetailColor);
            return;
        }

        Add(line.Time.Length > 0 ? line.Time + " " : "", TimeColor);
        Add(line.Tag.Length > 0 ? line.Tag + " " : "", line.Level switch
        {
            ConsoleLevel.Warning => WarningColor,
            ConsoleLevel.Error => ErrorColor,
            _ => InfoColor
        });
        Add(line.Message, line.Kind switch
        {
            ConsoleMessage.Warning => WarningColor,
            ConsoleMessage.Error => ErrorColor,
            ConsoleMessage.Ready => ReadyColor,
            ConsoleMessage.Player => PlayerColor,
            ConsoleMessage.Detail => DetailColor,
            _ => NormalColor
        }, bold: line.Kind == ConsoleMessage.Ready);
    }

    [GeneratedRegex(@"^(?<action>(Downloading( library)?|Installing|Generating|Unpacking|Starting) )(?<target>.*?)(?<rest> (\(|on ).*)?$")]
    private static partial Regex SetupLine();

    // El desplazamiento es el del propio editor, que así acompaña al seleccionar arrastrando.
    private void OnOutputLoaded(object sender, RoutedEventArgs e)
    {
        if (_scroller is not null || Find<ScrollViewer>(Output) is not { Content: FrameworkElement content } scroller)
            return;

        _scroller = scroller;
        scroller.ViewChanged += (_, _) => _follow = scroller.VerticalOffset >= scroller.ScrollableHeight - 2;
        content.SizeChanged += (_, _) => Follow();
        Follow();
    }

    // Con algo seleccionado no se mueve, para que no se escape lo que se está marcando.
    private void Follow()
    {
        if (_follow && Output.Document.Selection.Length == 0)
            DispatcherQueue.TryEnqueue(() => _scroller?.ChangeView(null, _scroller.ScrollableHeight, null, disableAnimation: true));
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if ((child as T ?? Find<T>(child)) is { } found)
                return found;
        }

        return null;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        Shell.CopyText(string.Join(Environment.NewLine, Lines ?? []));
        CopyIcon.Glyph = CopiedGlyph;
        _copied.Stop();
        _copied.Start();
    }
}
