using System.Text.Json;
using McServerManager.Core;

namespace McServerManager.App.Services;

/// <summary>
/// Las conexiones de Bore: se guardan en %APPDATA% y viven mientras la aplicación esté abierta.
/// Al volver a abrirla aparecen detenidas.
/// </summary>
internal sealed class TunnelService : IDisposable
{
    private readonly string _file = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "McServerManager", "connections.json");

    private readonly List<BoreTunnel> _tunnels = [];

    public TunnelService()
    {
        foreach (var settings in Load())
            Track(settings);
    }

    public event Action? Changed;

    public IReadOnlyList<BoreTunnel> Tunnels => _tunnels;

    public BoreTunnel Add(TunnelSettings settings)
    {
        var tunnel = Track(settings);
        Save();
        Changed?.Invoke();
        return tunnel;
    }

    public void Remove(BoreTunnel tunnel)
    {
        tunnel.Stop();
        _tunnels.Remove(tunnel);
        Save();
        Changed?.Invoke();
    }

    public void Dispose()
    {
        foreach (var tunnel in _tunnels)
            tunnel.Stop();
    }

    private BoreTunnel Track(TunnelSettings settings)
    {
        var tunnel = new BoreTunnel(settings);
        tunnel.Changed += () => Changed?.Invoke();
        _tunnels.Add(tunnel);
        return tunnel;
    }

    private List<TunnelSettings> Load()
    {
        try
        {
            return File.Exists(_file)
                ? JsonSerializer.Deserialize<List<TunnelSettings>>(File.ReadAllText(_file)) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return [];
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_tunnels.Select(tunnel => tunnel.Settings)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
        }
    }
}
