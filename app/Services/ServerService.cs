using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using McServerManager.Core;
using Microsoft.UI.Dispatching;

namespace McServerManager.App.Services;

/// <summary>
/// Los servidores y el único que puede estar encendido. Todo lo que expone se usa desde el hilo
/// de interfaz; lo que llega del proceso se le pasa aquí.
/// </summary>
internal sealed class ServerService
{
    private const int MaxConsoleLines = 2000;

    private readonly DispatcherQueue _ui;
    private readonly SettingsService _settings;
    private readonly string _root;
    private readonly ConcurrentQueue<string> _pending = new();
    private readonly DispatcherQueueTimer _flush;
    private readonly DispatcherQueueTimer _watch;

    // Carpetas de los servidores encendidos fuera de la aplicación (scripts o start.bat).
    private HashSet<string> _external = new(StringComparer.OrdinalIgnoreCase);
    private bool _scanning;

    // Los de fuera a los que se les ha pedido parar y aún no han terminado.
    private readonly HashSet<string> _stopping = new(StringComparer.OrdinalIgnoreCase);

    public ServerService(DispatcherQueue ui, SettingsService settings, string root)
    {
        _ui = ui;
        _settings = settings;
        _root = root;

        // La consola se vuelca por tandas: un arranque escribe cientos de líneas de golpe.
        _flush = ui.CreateTimer();
        _flush.Interval = TimeSpan.FromMilliseconds(150);
        _flush.Tick += (_, _) => FlushConsole();
        _flush.Start();

        settings.Changed += RaiseChanged;

        // Los de fuera no avisan: se miran cada poco.
        _watch = ui.CreateTimer();
        _watch.Interval = TimeSpan.FromSeconds(3);
        _watch.Tick += async (_, _) => await ScanAsync();
        _watch.Start();
        _ = ScanAsync();

        _ = AppChannel.ListenAsync(StopOwnAsync);
    }

    public event Action? Changed;

    public AppPaths Paths => new(_root, _settings.Current.ServersFolder);

    public ServerProcess? Active { get; private set; }

    /// <summary>El servidor encendido, o el último que lo estuvo: la consola es suya.</summary>
    public ServerEntry? ConsoleOwner { get; private set; }

    public ObservableCollection<string> Console { get; } = [];

    public bool IsCreating { get; private set; }

    public IReadOnlyList<ServerEntry> Find() => ServerCatalog.Find(Paths)
        .OrderByDescending(server => Version.TryParse(server.Version, out var version) ? version : new Version())
        .ThenBy(server => server.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public string DirectoryOf(ServerEntry server) => Paths.ServerDirectory(server.Version, server.Name);

    public ServerState StateOf(ServerEntry server) =>
        IsOwn(server) ? Active!.State
        : _stopping.Contains(DirectoryOf(server)) ? ServerState.Stopping
        : IsExternal(server) ? ServerState.Running
        : ServerState.Stopped;

    /// <summary>True si es el que ha encendido la aplicación: solo de él tiene la consola.</summary>
    public bool IsOwn(ServerEntry server) => Active is not null && server == ConsoleOwner;

    public bool IsExternal(ServerEntry server) => _external.Contains(DirectoryOf(server));

    /// <summary>Solo puede haber uno encendido, se haya abierto donde se haya abierto.</summary>
    public bool IsAnyRunning => Active is not null || _external.Count > 0;

    /// <summary>El servidor encendido, o null si no hay ninguno.</summary>
    public ServerEntry? Running => Active is not null ? ConsoleOwner : Find().FirstOrDefault(IsExternal);

    /// <summary>
    /// Enciende un servidor, salvo que ya haya otro encendido. Devuelve el error si no se puede.
    /// </summary>
    public string? Start(ServerEntry server)
    {
        if (IsAnyRunning)
            return null;

        try
        {
            // Puede haberse abierto fuera justo ahora.
            if (ServerControl.FindRunning(Paths) is not null)
                return Strings.ServerIsRunning;

            var process = new ServerProcess(DirectoryOf(server));
            process.OutputReceived += _pending.Enqueue;
            process.Changed += () => _ui.TryEnqueue(() => OnProcessChanged(process));

            _pending.Clear();
            Console.Clear();
            process.Start();

            Active = process;
            ConsoleOwner = server;
            RaiseChanged();
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return ex.Message;
        }
    }

    public void Send(string command) => Active?.Send(command);

    /// <summary>Para el servidor encendido. Devuelve el error si no se puede.</summary>
    public async Task<string?> StopAsync(ServerEntry server)
    {
        if (IsOwn(server))
        {
            Active!.Stop();
            return null;
        }

        var directory = DirectoryOf(server);
        _stopping.Add(directory);
        RaiseChanged();

        try
        {
            await Task.Run(() => ServerControl.StopAsync(directory));
            _external.Remove(directory);
            return null;
        }
        catch (IOException ex)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return ex.Message;
        }
        finally
        {
            _stopping.Remove(directory);
            RaiseChanged();
        }
    }

    public void Delete(ServerEntry server)
    {
        ServerControl.Delete(DirectoryOf(server));

        if (server == ConsoleOwner)
        {
            ConsoleOwner = null;
            Console.Clear();
        }

        RaiseChanged();
    }

    public void SetCreating(bool creating)
    {
        IsCreating = creating;
        RaiseChanged();
    }

    public void RaiseChanged() => Changed?.Invoke();

    private void OnProcessChanged(ServerProcess process)
    {
        if (process == Active && process.State == ServerState.Stopped)
            Active = null;

        RaiseChanged();
    }

    // Un script pide parar un servidor: si es el de la aplicación, se le envía stop.
    private Task<bool> StopOwnAsync(string directory)
    {
        var answer = new TaskCompletionSource<bool>();

        _ui.TryEnqueue(() =>
        {
            var isOwn = Active is not null
                        && Path.GetFullPath(Active.Directory).Equals(directory, StringComparison.OrdinalIgnoreCase);

            if (isOwn)
                Active!.Stop();

            answer.SetResult(isOwn);
        });

        return answer.Task;
    }

    private async Task ScanAsync()
    {
        if (_scanning)
            return;

        _scanning = true;

        try
        {
            var own = Active?.Directory;
            var directories = Find().Select(DirectoryOf).Where(directory => directory != own).ToList();
            var running = await Task.Run(() => directories.Where(ServerControl.IsRunning).ToList());

            // El propio puede haberse encendido mientras se miraba.
            running.Remove(Active?.Directory ?? "");

            if (!_external.SetEquals(running))
            {
                _external = new HashSet<string>(running, StringComparer.OrdinalIgnoreCase);
                RaiseChanged();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }
        finally
        {
            _scanning = false;
        }
    }

    private void FlushConsole()
    {
        while (_pending.TryDequeue(out var line))
        {
            Console.Add(line);

            if (Console.Count > MaxConsoleLines)
                Console.RemoveAt(0);
        }
    }
}
