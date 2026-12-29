using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace McServerManager.App.Pages;

/// <summary>
/// Los jugadores conectados y los baneados, con su estado y sus acciones. Las acciones son
/// comandos de la consola, así que solo están con el servidor encendido.
/// </summary>
internal sealed partial class PlayersView : Grid
{
    private readonly CardGrid _cards = new() { MinColumnWidth = 360 };
    private readonly TextBlock _empty = new()
    {
        Text = Strings.NoPlayers,
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 28, 0, 32),
        Opacity = 0.7
    };

    private ServerService? _servers;
    private string _shown = "";

    public PlayersView()
    {
        // El margen derecho es el hueco de la barra de desplazamiento, que se pinta encima del contenido.
        var content = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        content.Children.Add(_empty);
        content.Children.Add(_cards);
        Children.Add(new ScrollViewer { Content = content });
    }

    /// <summary>Rehace las tarjetas solo si algo ha cambiado, para que no parpadeen.</summary>
    public void Update(ServerService servers, ServerEntry server)
    {
        _servers = servers;

        var directory = servers.DirectoryOf(server);
        // Solo del que ha encendido la aplicación se sabe quién hay y se le pueden enviar comandos.
        var isOwn = servers.IsOwn(server);
        var online = isOwn ? servers.Active!.Players : [];
        var canAct = isOwn && servers.StateOf(server) == ServerState.Running;
        var operators = PlayerList.Operators(directory);
        var banned = PlayerList.Banned(directory);

        var players = online.Union(banned, StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(name => new Player(
                name,
                online.Contains(name, StringComparer.OrdinalIgnoreCase),
                operators.Contains(name),
                banned.Contains(name)))
            .ToList();

        var state = $"{canAct}|{string.Join(';', players)}";

        if (state == _shown)
            return;

        _shown = state;
        _empty.Visibility = players.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _cards.Children.Clear();

        foreach (var player in players)
            _cards.Children.Add(Card(player, canAct));
    }

    private sealed record Player(string Name, bool IsOnline, bool IsOperator, bool IsBanned);

    private Border Card(Player player, bool canAct)
    {
        var face = new Image { Width = 32, Height = 32 };
        var placeholder = new FontIcon { Glyph = "\uE77B", FontSize = 20 };
        var avatar = new Grid { Width = 32, Height = 32 };
        avatar.Children.Add(placeholder);
        avatar.Children.Add(face);
        _ = LoadFaceAsync(player.Name, face, placeholder);

        var status = new List<string> { player.IsBanned ? Strings.PlayerBanned : player.IsOnline ? Strings.PlayerOnline : Strings.PlayerOffline };

        if (player.IsOperator)
            status.Add(Strings.PlayerOperator);

        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock
        {
            Text = player.Name,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"]
        });
        names.Children.Add(new TextBlock
        {
            Text = string.Join(Strings.ListSeparator, status),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Opacity = 0.7
        });

        // Una fila: cara, nombre y, al final, los botones.
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        SetColumn(names, 1);
        row.Children.Add(avatar);
        row.Children.Add(names);

        if (canAct)
        {
            var actions = Actions(player);
            SetColumn(actions, 2);
            row.Children.Add(actions);
        }

        return new Border { Style = (Style)Application.Current.Resources["CardStyle"], Child = row };
    }

    private StackPanel Actions(Player player)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };

        // Solo icono: el nombre de la acción sale al pasar el ratón.
        void Add(string glyph, string text, string command)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 14 },
                Width = 40,
                Height = 36,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            ToolTipService.SetToolTip(button, text);
            AutomationProperties.SetName(button, text);
            button.Click += (_, _) => _servers!.Send($"{command} {player.Name}");
            actions.Children.Add(button);
        }

        if (player.IsOnline)
            Add("\uF3B1", Strings.Kick, "kick");

        if (player.IsBanned)
            Add("\uE7A7", Strings.Unban, "pardon");
        else
            Add("\uE733", Strings.Ban, "ban");

        if (player.IsOperator)
            Add("\uE735", Strings.RemoveOperator, "deop");
        else
            Add("\uE734", Strings.MakeOperator, "op");

        return actions;
    }

    private static async Task LoadFaceAsync(string name, Image face, FontIcon placeholder)
    {
        if (await PlayerFaces.GetAsync(name) is not { } source)
            return;

        face.Source = source;
        placeholder.Visibility = Visibility.Collapsed;
    }
}
