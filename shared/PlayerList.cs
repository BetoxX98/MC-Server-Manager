using System.Text.Json;
using System.Text.RegularExpressions;

namespace McServerManager.Core;

/// <summary>Las listas de jugadores que el servidor guarda en su carpeta.</summary>
public static partial class PlayerList
{
    public static IReadOnlySet<string> Operators(string serverDirectory) => Read(serverDirectory, "ops");

    public static IReadOnlySet<string> Banned(string serverDirectory) => Read(serverDirectory, "banned-players");

    // Desde la 1.7.6 son .json; antes, .txt con un nombre por línea (y datos tras "|").
    private static IReadOnlySet<string> Read(string serverDirectory, string list)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var json = Path.Combine(serverDirectory, list + ".json");
        var text = Path.Combine(serverDirectory, list + ".txt");

        try
        {
            if (File.Exists(json))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(json));

                foreach (var entry in document.RootElement.EnumerateArray())
                {
                    if (entry.TryGetProperty("name", out var name) && name.GetString() is { } value)
                        names.Add(value);
                }
            }
            else if (File.Exists(text))
            {
                foreach (var line in File.ReadLines(text).Where(line => !line.StartsWith('#')))
                    names.Add(line.Split('|')[0].Trim());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // El servidor puede estar escribiéndolo justo ahora: se volverá a leer.
            SessionLog.Write(LogLevel.Info, string.Format(Strings.LogListUnreadable, list, ex.Message));
        }

        // Los nombres acaban en comandos de consola: solo los que son válidos.
        names.RemoveWhere(name => !ValidName().IsMatch(name));
        return names;
    }

    [GeneratedRegex(@"^\w{1,16}$")]
    private static partial Regex ValidName();
}
