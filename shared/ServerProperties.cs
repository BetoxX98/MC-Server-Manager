using System.Text.RegularExpressions;

namespace McServerManager.Core;

/// <summary>Lee y modifica el server.properties de un servidor sin tocar el resto de líneas.</summary>
public static partial class ServerProperties
{
    public const string FileName = "server.properties";
    public const int DefaultPort = 25565;

    public static IReadOnlyDictionary<string, string> Read(string serverDirectory)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in ReadLines(serverDirectory))
        {
            if (Split(line) is var (key, value))
                values[key] = Unescape(value);
        }

        return values;
    }

    /// <summary>Cambia una propiedad, o la añade al final si no estaba.</summary>
    public static void Set(string serverDirectory, string key, string value)
    {
        var lines = ReadLines(serverDirectory).ToList();
        var index = lines.FindIndex(line => Split(line)?.Key == key);
        var updated = $"{key}={Escape(value)}";

        if (index < 0)
            lines.Add(updated);
        else
            lines[index] = updated;

        File.WriteAllLines(Path.Combine(serverDirectory, FileName), lines);
    }

    public static int Port(string serverDirectory) =>
        Read(serverDirectory).TryGetValue("server-port", out var value) && int.TryParse(value, out var port)
            ? port
            : DefaultPort;

    // Las secuencias \uXXXX se dejan como están, tanto al leer como al escribir.
    public static string Escape(string value) => LoneBackslash().Replace(value, @"\\");

    private static string Unescape(string value) => EscapedCharacter().Replace(value, "$1");

    private static IEnumerable<string> ReadLines(string serverDirectory)
    {
        var file = Path.Combine(serverDirectory, FileName);

        return File.Exists(file) ? File.ReadAllLines(file) : [];
    }

    private static (string Key, string Value)? Split(string line)
    {
        var separator = line.IndexOf('=');

        return line.StartsWith('#') || separator <= 0 ? null : (line[..separator], line[(separator + 1)..]);
    }

    [GeneratedRegex(@"\\(?!u[0-9a-fA-F]{4})")]
    private static partial Regex LoneBackslash();

    [GeneratedRegex(@"\\(?!u[0-9a-fA-F]{4})(.)")]
    private static partial Regex EscapedCharacter();
}
