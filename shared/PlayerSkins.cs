using System.Text.Json;

namespace McServerManager.Core;

/// <summary>Skins de los jugadores, con la API pública de Mojang.</summary>
public static class PlayerSkins
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>El PNG de la skin, o null si no hay cuenta con ese nombre, no tiene skin propia o falla la red.</summary>
    public static async Task<byte[]?> DownloadAsync(string playerName)
    {
        try
        {
            using var account = await GetJsonAsync($"https://api.mojang.com/users/profiles/minecraft/{Uri.EscapeDataString(playerName)}");
            var id = account.RootElement.GetProperty("id").GetString();

            using var profile = await GetJsonAsync($"https://sessionserver.mojang.com/session/minecraft/profile/{id}");
            var encoded = profile.RootElement.GetProperty("properties").EnumerateArray()
                .First(property => property.GetProperty("name").GetString() == "textures")
                .GetProperty("value").GetBytesFromBase64();

            using var textures = JsonDocument.Parse(encoded);

            if (!textures.RootElement.GetProperty("textures").TryGetProperty("SKIN", out var skin))
                return null;

            // Mojang devuelve la dirección con http.
            var url = new UriBuilder(skin.GetProperty("url").GetString()!) { Scheme = "https", Port = -1 };
            return await Http.GetByteArrayAsync(url.Uri);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            SessionLog.Write(LogLevel.Info, string.Format(Strings.LogNoSkin, playerName, ex.Message));
            return null;
        }
    }

    private static async Task<JsonDocument> GetJsonAsync(string url) => JsonDocument.Parse(await Http.GetStringAsync(url));
}
