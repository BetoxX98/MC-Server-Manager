using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App.Pages;

/// <summary>
/// El asistente de creación. Pide lo mismo que create-server.cs, con sus mismos valores por
/// defecto y límites, en cuatro pasos: básico, servidor, mundo y final.
/// </summary>
internal sealed partial class CreatePage : UserControl, IPage
{
    private readonly ServerService _servers;
    private readonly IReadOnlyList<MinecraftVersion> _versions = [];
    private readonly FrameworkElement[] _steps;
    private IReadOnlyList<string> _modpacks = [];
    private int _step;
    private bool _done;

    public CreatePage(ServerService servers)
    {
        _servers = servers;
        InitializeComponent();
        _steps = [BasicStep, ServerStep, WorldStep, FinishStep];

        SetDefaults();

        try
        {
            _versions = VersionCatalog.Load(servers.Paths.CatalogFile);
            VersionBox.ItemsSource = _versions.Select(version => version.Minecraft).ToList();
            VersionBox.SelectedIndex = 0;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
        {
            ShowError(ex);
        }

        ShowStep(0);
    }

    public event Action? Finished;

    /// <summary>Se ha creado y encendido: hay que ir a su detalle.</summary>
    public event Action<ServerEntry>? Started;

    public string Title => Strings.CreateServer;

    public void Show() => ShowStep(_step);

    public void Hide()
    {
    }

    private MinecraftVersion? SelectedVersion =>
        VersionBox.SelectedIndex >= 0 ? _versions[VersionBox.SelectedIndex] : null;

    private ServerType SelectedType =>
        (TypeBox.SelectedItem as TypeOption)?.Type ?? ServerType.Vanilla;

    #region Form

    private void SetDefaults()
    {
        var launch = new LaunchSettings();
        var game = new GameSettings();

        SetRange(RamBox, launch.RamGb, GameOptions.MinRamGb, GameOptions.MaxRamGb);
        SetRange(PortBox, game.Port, GameOptions.MinPort, GameOptions.MaxPort);
        SetRange(PlayersBox, game.MaxPlayers, GameOptions.MinPlayers, GameOptions.MaxPlayers);
        OnlineModeSwitch.IsOn = game.OnlineMode;
        GameModeBox.ItemsSource = Labels.GameModes();
        GameModeBox.SelectedIndex = GameOptions.GameModes.IndexOf(game.GameMode);
        DifficultyBox.ItemsSource = Labels.Difficulties();
        DifficultyBox.SelectedIndex = GameOptions.Difficulties.IndexOf(game.Difficulty);
    }

    private static void SetRange(NumberBox box, int value, int min, int max)
    {
        box.Minimum = min;
        box.Maximum = max;
        box.Value = value;
    }

    // Una casilla vacía deja el valor en NaN: se usa el valor por defecto.
    private static int Number(NumberBox box, int defaultValue) =>
        double.IsNaN(box.Value) ? defaultValue : (int)Math.Round(box.Value);

    private ServerConfiguration Configuration()
    {
        var launch = new LaunchSettings();
        var game = new GameSettings();

        return new ServerConfiguration(
            new LaunchSettings(Number(RamBox, launch.RamGb)),
            new GameSettings(
                MaxPlayers: Number(PlayersBox, game.MaxPlayers),
                GameMode: GameOptions.GameModes[GameModeBox.SelectedIndex],
                Difficulty: GameOptions.Difficulties[DifficultyBox.SelectedIndex],
                Port: Number(PortBox, game.Port),
                OnlineMode: OnlineModeSwitch.IsOn));
    }

    // Los modpacks solo se ofrecen con Fabric. La tarjeta se ve aunque no haya ninguno, para poder
    // abrir su carpeta y añadirlos.
    private void UpdateChoices()
    {
        var version = SelectedVersion;
        var fabricIsAvailable = version?.FabricServer is not null;

        var isFabric = version is not null && SelectedType == ServerType.Fabric;
        var selected = ModpackBox.SelectedItem as string;

        _modpacks = isFabric ? _servers.Paths.Modpacks(version!) : [];
        var names = _modpacks.Select(file => Path.GetFileNameWithoutExtension(file)!).Prepend(Strings.ModpackNone).ToList();

        // Al releer la carpeta se conserva lo que estuviera elegido.
        ModpackBox.ItemsSource = names;
        ModpackBox.SelectedIndex = Math.Max(0, names.IndexOf(selected ?? Strings.ModpackNone));
        ModpackCard.Visibility = isFabric ? Visibility.Visible : Visibility.Collapsed;
        ModpackCard.Description = isFabric && _modpacks.Count == 0 ? Strings.NoModpacks : null!;
    }

    private void OnModpacksFolderClick(object sender, RoutedEventArgs e)
    {
        if (SelectedVersion is { } version)
            Shell.OpenFolder(_servers.Paths.ModpacksDirectory(version));
    }

    /// <summary>Se vuelve a la ventana: puede haber modpacks nuevos en la carpeta.</summary>
    public void OnWindowActivated()
    {
        if (_servers.IsCreating || _done)
            return;

        UpdateChoices();
        ShowStep(_step);
    }

    // Fabric solo está en la lista si la versión lo tiene.
    private void OnChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        var type = SelectedType;
        List<TypeOption> types = [new(ServerType.Vanilla)];

        if (SelectedVersion?.FabricServer is not null)
            types.Add(new(ServerType.Fabric));

        TypeBox.ItemsSource = types;
        TypeBox.SelectedItem = types.FirstOrDefault(option => option.Type == type) ?? types[0];
        UpdateChoices();
    }

    private void OnTypeChanged(object sender, SelectionChangedEventArgs e) => UpdateChoices();

    #endregion

    #region Steps

    private void ShowStep(int step)
    {
        _step = step;

        for (var i = 0; i < _steps.Length; i++)
            _steps[i].Visibility = i == step ? Visibility.Visible : Visibility.Collapsed;

        Pips.SelectedPageIndex = step;

        var isLast = step == _steps.Length - 1;

        if (isLast && !_servers.IsCreating && !_done)
        {
            ShowSummary();
            StartCard.Visibility = !_servers.IsAnyRunning ? Visibility.Visible : Visibility.Collapsed;
        }

        BackButton.Visibility = step > 0 && !_servers.IsCreating && !_done ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = _done ? Strings.Done : isLast ? Strings.Create : Strings.Next;

        var canContinue = _done || (!_servers.IsCreating && SelectedVersion is not null);
        NextButton.Visibility = canContinue ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowSummary()
    {
        var configuration = Configuration();
        var game = configuration.Game;

        Summary.Children.Clear();
        Summary.RowDefinitions.Clear();

        AddRow(Strings.ServerName, NameBox.Text, "SubtitleTextBlockStyle");
        AddRow(Strings.Version, SelectedVersion?.Minecraft ?? "");
        AddRow(Strings.ServerType, SelectedType.ToString());

        if (SelectedType == ServerType.Fabric)
            AddRow(Strings.Modpack, ModpackBox.SelectedItem as string ?? Strings.ModpackNone);

        AddRow(Strings.Ram, string.Format(Strings.RamValue, configuration.Launch.RamGb));
        AddRow(Strings.Port, game.Port.ToString());
        AddRow(Strings.MaxPlayers, game.MaxPlayers.ToString());
        AddRow(Strings.OnlineMode, game.OnlineMode ? Strings.On : Strings.Off);
        AddRow(Strings.GameMode, (string)GameModeBox.SelectedItem);
        AddRow(Strings.Difficulty, (string)DifficultyBox.SelectedItem);
    }

    private void AddRow(string label, string value, string valueStyle = "BodyTextBlockStyle")
    {
        var row = Summary.RowDefinitions.Count;
        Summary.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Más apagada que el valor, sin fijar un color para que siga al tema.
        var name = new TextBlock
        {
            Text = label,
            Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.7
        };

        var content = new TextBlock
        {
            Text = value,
            Style = (Style)Application.Current.Resources[valueStyle],
            TextWrapping = TextWrapping.Wrap
        };

        Grid.SetRow(name, row);
        Grid.SetRow(content, row);
        Grid.SetColumn(content, 1);
        Summary.Children.Add(name);
        Summary.Children.Add(content);
    }

    private void OnEulaChanged(object sender, RoutedEventArgs e)
    {
        if (EulaSwitch.IsOn)
            Message.IsOpen = false;
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        Message.IsOpen = false;
        ShowStep(_step - 1);
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_done)
        {
            Finished?.Invoke();
            return;
        }

        Message.IsOpen = false;

        if (_step == 0 && NameError() is { } nameError)
        {
            ShowError(nameError);
            return;
        }

        if (_step < _steps.Length - 1)
            ShowStep(_step + 1);
        else if (!EulaSwitch.IsOn)
        {
            // El botón está siempre: se avisa al pulsarlo sin haber aceptado.
            Message.Severity = InfoBarSeverity.Warning;
            Message.Message = Strings.EulaRequired;
            Message.IsOpen = true;
            Message.StartBringIntoView();
        }
        else
            await CreateAsync();
    }

    private string? NameError() => ServerName.GetError(NameBox.Text, _servers.Paths, SelectedVersion);

    #endregion

    #region Creation

    private async Task CreateAsync()
    {
        if (SelectedVersion is not { } version || _servers.IsCreating)
            return;

        if (NameError() is { } nameError)
        {
            ShowError(nameError);
            return;
        }

        var paths = _servers.Paths;
        var name = NameBox.Text;
        var type = SelectedType;
        var modpackFile = ModpackBox.SelectedIndex > 0 ? _modpacks[ModpackBox.SelectedIndex - 1] : null;
        var configuration = Configuration();
        var start = StartSwitch.IsOn;

        _servers.SetCreating(true);
        Options.Visibility = Visibility.Collapsed;
        ProgressPanel.Visibility = Visibility.Visible;
        ShowStep(_step);

        try
        {
            using var http = new HttpClient();
            var creator = new ServerCreator(paths, new Downloader(http));

            // Fuera del hilo de interfaz: las descargas y la descompresión lo bloquearían.
            await Task.Run(async () =>
            {
                var modpack = modpackFile is null ? null : Modpack.Load(modpackFile);
                var server = new NewServer(name, version, type, modpack, configuration);
                SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerRequested, name, type, version.Minecraft, configuration));

                await creator.DownloadRuntimeAsync(server, Track);
                await creator.DownloadModsAsync(server, Track);
                creator.Create(server, extract =>
                {
                    Report(Strings.ExtractingJava, null);
                    extract();
                });
            });

            _done = true;
            ProgressPanel.Visibility = Visibility.Collapsed;
            Message.Severity = InfoBarSeverity.Success;
            Message.Message = string.Format(Strings.ServerReady, paths.ServerDirectory(version.Minecraft, name));
            Message.IsOpen = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                                       or TaskCanceledException or JsonException or InvalidDataException
                                       or Win32Exception)
        {
            ProgressPanel.Visibility = Visibility.Collapsed;
            Options.Visibility = Visibility.Visible;
            ShowError(ex);
        }
        finally
        {
            _servers.SetCreating(false);
            ShowStep(_step);
        }

        if (_done && start && !_servers.IsAnyRunning)
        {
            var entry = new ServerEntry(version.Minecraft, name);

            if (_servers.Start(entry) is { } error)
                ShowError(error);
            else if (IsLoaded)
                Started?.Invoke(entry);
        }
    }

    private IDownloadProgress Track(string label) => new DownloadProgress(this, label);

    /// <summary>Se puede llamar desde cualquier hilo. Un valor null deja la barra indeterminada.</summary>
    private void Report(string text, double? percentage) => DispatcherQueue.TryEnqueue(() =>
    {
        ProgressText.Text = text;
        Progress.IsIndeterminate = percentage is null;
        Progress.Value = percentage ?? 0;
    });

    private void ShowError(Exception ex)
    {
        SessionLog.Write(LogLevel.Error, ex.ToString());
        ShowError(ex.Message);
    }

    private void ShowError(string message)
    {
        Message.Severity = InfoBarSeverity.Error;
        Message.Message = message;
        Message.IsOpen = true;
    }

    private sealed class DownloadProgress(CreatePage page, string label) : IDownloadProgress
    {
        private readonly Stopwatch _sinceReport = Stopwatch.StartNew();
        private long? _total;
        private long _received;

        public void AlreadyDownloaded() => page.Report(string.Format(Strings.AlreadyDownloaded, label), 100);

        public void Started(long? totalBytes)
        {
            _total = totalBytes;
            page.Report(label, totalBytes is null ? null : 0);
        }

        public void Advanced(int bytes)
        {
            _received += bytes;

            // Llegan miles de avisos: basta con pintar unos pocos por segundo.
            if (_total is { } total && (_sinceReport.ElapsedMilliseconds >= 100 || _received >= total))
            {
                _sinceReport.Restart();
                page.Report(label, 100.0 * _received / total);
            }
        }
    }

    #endregion
}
