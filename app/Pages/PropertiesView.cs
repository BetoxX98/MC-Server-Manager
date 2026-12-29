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
    private string _directory = "";

    public PropertiesView()
    {
        RowSpacing = 4;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());

        AutomationProperties.SetName(_filter, Strings.FilterByName);
        AutomationProperties.SetName(_category, Strings.Category);
        _filter.TextChanged += (_, _) => ApplyFilter();
        _category.SelectionChanged += (_, _) => ApplyFilter();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        bar.Children.Add(_filter);
        bar.Children.Add(_category);
        Children.Add(bar);

        var scroller = new ScrollViewer { Content = _sections };
        SetRow(scroller, 1);
        Children.Add(scroller);
    }

    private sealed record Section(PropertyCategory Category, FrameworkElement Root, CardGrid Cards, Button Toggle);

    /// <summary>Lee el fichero y monta una tarjeta por propiedad. Se guarda al cambiarla.</summary>
    public void Load(string directory)
    {
        _directory = directory;
        _sections.Children.Clear();
        _groups.Clear();

        var values = ServerProperties.Read(directory);

        foreach (var category in Enum.GetValues<PropertyCategory>())
        {
            var name = Labels.Category(category);
            var keys = values.Keys.Where(key => PropertyCategories.Of(key) == category).Order().ToList();

            if (keys.Count == 0)
                continue;

            var cards = new CardGrid();

            foreach (var key in keys)
                cards.Children.Add(Card(key, values[key]));

            AddSection(category, name, cards);
        }

        _category.ItemsSource = _groups.Select(group => Labels.Category(group.Category)).Prepend(Strings.AllCategories).ToList();
        _category.SelectedIndex = 0;
        ApplyFilter();
    }

    // Nombre a la izquierda, botón de plegar a la derecha, una línea fina y sus tarjetas.
    private void AddSection(PropertyCategory category, string name, CardGrid cards)
    {
        var header = new Grid { Margin = new Thickness(2, 12, 0, 2), ColumnSpacing = 8 };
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

        var toggle = new Button
        {
            Width = 40,
            Height = 32,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        toggle.Click += (_, _) =>
        {
            if (!_collapsed.Remove(category))
                _collapsed.Add(category);

            ApplyFilter();
        };
        SetColumn(toggle, 2);
        header.Children.Add(toggle);

        var section = new StackPanel();
        section.Children.Add(header);
        section.Children.Add(new Border
        {
            Style = (Style)Application.Current.Resources["DividerStyle"],
            Margin = new Thickness(0, 0, 0, 8)
        });
        section.Children.Add(cards);
        _sections.Children.Add(section);
        _groups.Add(new Section(category, section, cards, toggle));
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
        group.Toggle.Content = new FontIcon { Glyph = expanded ? "\uE70E" : "\uE70D", FontSize = 12 };
        ToolTipService.SetToolTip(group.Toggle, action);
        AutomationProperties.SetName(group.Toggle, action);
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
            group.Toggle.Visibility = filtering ? Visibility.Collapsed : Visibility.Visible;
            ShowExpanded(group, filtering || !_collapsed.Contains(group.Category));
            group.Cards.InvalidateMeasure();
        }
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
        if (value is "true" or "false")
        {
            var toggle = new ToggleSwitch { IsOn = value == "true", MinWidth = 0, OnContent = Strings.On, OffContent = Strings.Off };
            toggle.Toggled += (_, _) => Save(key, toggle.IsOn ? "true" : "false");
            AutomationProperties.SetName(toggle, key);
            return toggle;
        }

        var box = new TextBox { Text = value };
        var saved = value;
        box.LostFocus += (_, _) =>
        {
            if (box.Text != saved)
                Save(key, saved = box.Text);
        };
        AutomationProperties.SetName(box, key);
        return box;
    }

    private void Save(string key, string value)
    {
        try
        {
            ServerProperties.Set(_directory, key, value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }
    }
}
