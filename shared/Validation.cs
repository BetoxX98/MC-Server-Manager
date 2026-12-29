using System.Collections.Immutable;

namespace McServerManager.Core;

/// <summary>Valores y límites admitidos. Valen igual para las preguntas, los parámetros y la aplicación.</summary>
public static class GameOptions
{
    // El orden importa: la posición es el número que esperan las versiones antiguas.
    public static readonly ImmutableArray<string> GameModes = ["survival", "creative", "adventure", "spectator"];
    public static readonly ImmutableArray<string> Difficulties = ["peaceful", "easy", "normal", "hard"];

    public const int MinRamGb = 1, MaxRamGb = 64;
    public const int MinPlayers = 1, MaxPlayers = 1000;
    public const int MinPort = 1, MaxPort = 65535;
}

public static class ServerName
{
    // El nombre se usa como carpeta: debe ser válido en Windows y no repetirse en su versión.
    // Sin versión solo se puede comprobar que sea válido.
    public static string? GetError(string name, AppPaths paths, MinecraftVersion? version)
    {
        var isValid = !string.IsNullOrWhiteSpace(name)
                      && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
                      && name == name.Trim()
                      && !name.EndsWith('.');

        if (!isValid)
            return Strings.InvalidFolderName;

        return version is not null && Path.Exists(paths.ServerDirectory(version.Minecraft, name))
            ? string.Format(Strings.ServerExists, version.Minecraft)
            : null;
    }
}
