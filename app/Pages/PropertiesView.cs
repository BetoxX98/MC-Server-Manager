using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace McServerManager.App.Pages;

/// <summary>El server.properties por categorías, en rejilla, con filtro por nombre y categoría.</summary>
internal sealed partial class PropertiesView : Grid
{
    private readonly TextBox _filter = new() { PlaceholderText = Strings.FilterByName, Width = 280 };
    private readonly ComboBox _category = new() { MinWidth = 180 };
    // El margen derecho es el hueco de la barra de desplazamiento, que se pinta encima del contenido.
    private readonly StackPanel _sections = new() { Margin = new Thickness(0, 0, 16, 0) };
    private readonly List<Section> _groups = [];

    // Se recuerdan mientras se está en el servidor, aunque se cambie de pestaña.
    private readonly HashSet<PropertyCategory> _collapsed = [];
    // Lo que hay en el fichero y lo cambiado sin guardar.
    private readonly Dictionary<string, string> _saved = [];
    private readonly Dictionary<string, string> _changes = [];
    private readonly TextBlock _count = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    // Fijo abajo, en su propia fila: nunca tapa las tarjetas.
    private readonly Border _footer = new() { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };

    // Lo que se ve mientras se montan las tarjetas, y cuántas veces se ha pedido cargar.
    private readonly PropertiesSkeleton _skeleton = new() { Visibility = Visibility.Collapsed };
    private readonly Grid _top;
    private readonly ScrollViewer _scroller;
    private int _loads;

    // Lo justo para que el esqueleto llegue a pintarse antes de ocupar la interfaz.
    private static readonly TimeSpan SkeletonDelay = TimeSpan.FromMilliseconds(100);

    public PropertiesView()
    {
        RowSpacing = 4;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AutomationProperties.SetName(_filter, Strings.FilterByName);
        AutomationProperties.SetName(_category, Strings.Category);
        _filter.TextChanged += (_, _) => ApplyFilter();
        _category.SelectionChanged += (_, _) => ApplyFilter();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        bar.Children.Add(_filter);
        bar.Children.Add(_category);

        var top = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 16, 0) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        _count.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
        SetColumn(_count, 1);
        top.Children.Add(bar);
        top.Children.Add(_count);
        Children.Add(top);

        var save = new Button
        {
            Content = Strings.Save,
            MinWidth = 96,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"]
        };
        save.Click += async (_, _) => await SaveAsync();
        _footer.Child = save;
        _footer.BorderBrush = (Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"];
        SetRow(_footer, 2);
        Children.Add(_footer);

        var scroller = new ScrollViewer { Content = _sections };
        SetRow(scroller, 1);
        Children.Add(scroller);

        SetRowSpan(_skeleton, 3);
        Children.Add(_skeleton);
        _top = top;
        _scroller = scroller;
    }

    private sealed record Section(PropertyCategory Category, FrameworkElement Root, CardGrid Cards, Button Toggle, FontIcon Chevron);

    /// <summary>Guarda los cambios. Devuelve el error si no se puede.</summary>
    public Func<IReadOnlyDictionary<string, string>, string?>? SaveChanges { get; set; }

    public bool HasChanges => _changes.Count > 0;

    /// <summary>Lee el fichero y monta una tarjeta por propiedad. Nada se guarda hasta pulsar Guardar.</summary>
    public async void Load(string directory, string version)
    {
        var load = ++_loads;
        ShowSkeleton(true);
        await Task.Delay(SkeletonDelay);

        // Se ha vuelto a pedir mientras tanto: manda la última.
        if (load != _loads)
            return;

        Build(directory, version);
        ShowSkeleton(false);
    }

    private void ShowSkeleton(bool loading)
    {
        _skeleton.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        _top.Visibility = _scroller.Visibility = loading ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Build(string directory, string version)
    {
        _saved.Clear();
        _changes.Clear();
        ShowSave();
        _sections.Children.Clear();
        _groups.Clear();
        var values = ServerProperties.Read(directory);

        foreach (var category in Enum.GetValues<PropertyCategory>())
        {
            var name = Labels.Category(category);
            var keys = values.Keys.Where(key => PropertyCategories.Of(key) == category).Order().ToList();

            // La imagen del servidor va con lo general, aunque no sea una propiedad del fichero.
            var withIcon = category == PropertyCategory.General && ServerIcon.IsSupported(version);

            if (keys.Count == 0 && !withIcon)
                continue;

            var cards = new CardGrid();

            if (withIcon)
                cards.Children.Add(IconCard(directory));

            foreach (var key in keys)
                cards.Children.Add(Card(key, values[key]));

            AddSection(category, name, cards);
        }

        _category.ItemsSource = _groups.Select(group => Labels.Category(group.Category)).Prepend(Strings.AllCategories).ToList();
        _category.SelectedIndex = 0;
        ApplyFilter();
    }

    // Una fila que entera pliega y despliega (icono, nombre y flecha), una línea fina y sus tarjetas.
    private void AddSection(PropertyCategory category, string name, CardGrid cards)
    {
        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        header.Children.Add(new FontIcon { Glyph = IconOf(category), FontSize = 16, Opacity = 0.7 });

        var title = new TextBlock
        {
            Text = name.ToUpperInvariant(),
            VerticalAlignment = VerticalAlignment.Center,
            CharacterSpacing = 60,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Opacity = 0.7
        };
        SetColumn(title, 1);
        header.Children.Add(title);

        var chevron = new FontIcon { FontSize = 12, Margin = new Thickness(0, 0, 14, 0) };
        SetColumn(chevron, 2);
        header.Children.Add(chevron);

        var toggle = new Button
        {
            Content = header,
            Height = 32,
            Margin = new Thickness(0, 12, 0, 2),
            Padding = new Thickness(8, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        toggle.Click += (_, _) =>
        {
            if (!_collapsed.Remove(category))
                _collapsed.Add(category);

            ApplyFilter();
        };

        var section = new StackPanel();
        section.Children.Add(toggle);
        section.Children.Add(new Border
        {
            Style = (Style)Application.Current.Resources["DividerStyle"],
            Margin = new Thickness(0, 0, 0, 8)
        });
        section.Children.Add(cards);
        _sections.Children.Add(section);
        _groups.Add(new Section(category, section, cards, toggle, chevron));
    }

    // Glifos de Segoe Fluent Icons.
    private static string IconOf(PropertyCategory category) => category switch
    {
        PropertyCategory.General => "\uE713",        // engranaje
        PropertyCategory.Gameplay => "\uE7FC",       // mando
        PropertyCategory.World => "\uE774",          // globo
        PropertyCategory.Performance => "\uEC4A",    // velocímetro
        PropertyCategory.Network => "\uE968",        // red
        PropertyCategory.RemoteAccess => "\uE8AF",   // acceso remoto
        PropertyCategory.ResourcePack => "\uE7B8",   // paquete
        _ => "\uE712"                                // puntos suspensivos
    };

    private static void ShowExpanded(Section group, bool expanded)
    {
        var action = expanded ? Strings.CollapseSection : Strings.ExpandSection;

        group.Cards.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        group.Chevron.Glyph = expanded ? "\uE70E" : "\uE70D";
        AutomationProperties.SetName(group.Toggle, $"{action} {Labels.Category(group.Category)}");
    }

    private void ApplyFilter()
    {
        var text = _filter.Text.Trim();
        // La primera opción es "todas"; las demás, en el orden de las secciones.
        var selected = _category.SelectedIndex > 0 ? _groups[_category.SelectedIndex - 1] : null;

        foreach (var group in _groups)
        {
            var any = false;

            foreach (FrameworkElement card in group.Cards.Children)
            {
                var visible = ((string)card.Tag).Contains(text, StringComparison.OrdinalIgnoreCase);
                card.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                any |= visible;
            }

            group.Root.Visibility = any && (selected is null || selected == group)
                ? Visibility.Visible
                : Visibility.Collapsed;
            // Filtrando se ve todo lo que coincide, así que no hay nada que plegar.
            var filtering = text.Length > 0 || selected is not null;
            group.Toggle.IsHitTestVisible = group.Toggle.IsTabStop = !filtering;
            group.Chevron.Visibility = filtering ? Visibility.Collapsed : Visibility.Visible;
            ShowExpanded(group, filtering || !_collapsed.Contains(group.Category));
            group.Cards.InvalidateMeasure();
        }
    }

    private static Border IconCard(string directory)
    {
        var icon = new ServerIconCard();
        icon.Load(directory);

        // La etiqueta es por lo que se filtra, como las demás por su clave.
        return new Border { Style = (Style)Application.Current.Resources["CardStyle"], Child = icon, Tag = ServerIcon.FileName };
    }

    private Border Card(string key, string value)
    {
        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(Header(key));
        content.Children.Add(Editor(key, value));

        return new Border { Style = (Style)Application.Current.Resources["CardStyle"], Child = content, Tag = key };
    }

    // El nombre de la clave y el botón que la explica.
    private Grid Header(string key)
    {
        var header = new Grid { ColumnSpacing = 8, MinHeight = 24 };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock
        {
            Text = key,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        if (PropertyHelp.Of(key) is not { } help)
            return header;

        var button = new Button
        {
            Content = new FontIcon { Glyph = "\uE946", FontSize = 14 },
            Width = 32,
            Height = 24,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        ToolTipService.SetToolTip(button, Strings.WhatIsItFor);
        AutomationProperties.SetName(button, $"{Strings.WhatIsItFor} {key}");
        button.Click += async (_, _) => await new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = key,
            Content = HelpContent(help),
            CloseButtonText = Strings.Close
        }.ShowAsync();

        SetColumn(button, 1);
        header.Children.Add(button);
        return header;
    }

    // La frase corta destacada y, debajo, la explicación.
    private static ScrollViewer HelpContent(PropertyHelp.Help help)
    {
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = help.Summary,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"]
        });
        content.Children.Add(new TextBlock { Text = help.Detail, TextWrapping = TextWrapping.Wrap, LineHeight = 22 });

        return new ScrollViewer { Content = content };
    }

    private FrameworkElement Editor(string key, string value)
    {
        _saved[key] = value;

        if (value is "true" or "false")
        {
            var toggle = new ToggleSwitch { IsOn = value == "true", MinWidth = 0, OnContent = Strings.On, OffContent = Strings.Off };
            toggle.Toggled += (_, _) => Change(key, toggle.IsOn ? "true" : "false");
            AutomationProperties.SetName(toggle, key);
            return toggle;
        }

        var box = new TextBox { Text = value };
        box.TextChanged += (_, _) => Change(key, box.Text);
        AutomationProperties.SetName(box, key);
        return box;
    }

    // Volver al valor guardado no cuenta como cambio.
    private void Change(string key, string value)
    {
        if (_saved[key] == value)
            _changes.Remove(key);
        else
            _changes[key] = value;

        ShowSave();
    }

    // El contador arriba y el botón abajo, solo cuando hay cambios.
    private void ShowSave()
    {
        _footer.Visibility = _count.Visibility = HasChanges ? Visibility.Visible : Visibility.Collapsed;
        _count.Text = _changes.Count == 1
            ? Strings.OneSettingModified
            : string.Format(Strings.SettingsModified, _changes.Count);
    }

    private async Task SaveAsync()
    {
        if (SaveChanges?.Invoke(_changes) is { } error)
        {
            await ShowErrorAsync(error);
            return;
        }

        foreach (var (key, value) in _changes)
            _saved[key] = value;

        _changes.Clear();
        ShowSave();
    }

    private async Task ShowErrorAsync(string message) =>
        await new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = Strings.Error,
            Content = message,
            CloseButtonText = Strings.Ok
        }.ShowAsync();
}
