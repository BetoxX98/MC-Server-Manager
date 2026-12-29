using System.Globalization;
using System.Text.Json;
using McServerManager.Core;

namespace McServerManager.App;

/// <summary>Para qué sirve cada clave de server.properties, según Assets/property-help.json.</summary>
internal static class PropertyHelp
{
    /// <summary>Una frase para entenderlo de un vistazo y el contexto para quien quiera más.</summary>
    public sealed record Help(string Summary, string Detail);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<Dictionary<string, Dictionary<string, Help>>> Texts = new(Load);

    /// <summary>La explicación en el idioma de la aplicación, o null si la clave no está en el fichero.</summary>
    public static Help? Of(string key)
    {
        var language = (Strings.Culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;

        return Texts.Value.TryGetValue(key, out var texts)
            ? texts.GetValueOrDefault(language) ?? texts.GetValueOrDefault("en")
            : null;
    }

    private static Dictionary<string, Dictionary<string, Help>> Load()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Assets", "property-help.json");

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Help>>>(File.ReadAllText(file), Options) ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            SessionLog.Write(LogLevel.Error, ex.ToString());
            return [];
        }
    }
}
