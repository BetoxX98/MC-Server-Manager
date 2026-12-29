namespace McServerManager.Core;

/// <summary>Escribe la carpeta de un servidor a partir de lo que ya está descargado.</summary>
public static class ServerBuilder
{
    // A partir de la 1.14 server.properties usa nombres; antes usaba números.
    private static readonly Version NamedValuesSince = new(1, 14);

    public static void Create(
        string directory,
        MinecraftVersion version,
        ServerPackage package,
        string javaExecutable,
        ServerConfiguration configuration)
    {
        Directory.CreateDirectory(directory);

        File.Copy(package.CachedJar, Path.Combine(directory, package.JarName), overwrite: true);
        WriteEula(directory);
        WriteProperties(directory, version, configuration.Game);
        WriteStartScript(directory, javaExecutable, package.JarName, configuration.Launch);

        if (ServerIcon.IsSupported(version.Minecraft))
            ServerIcon.WriteDefault(directory);

        if (package.Type == ServerType.Fabric)
            Directory.CreateDirectory(Path.Combine(directory, "mods"));

        SessionLog.Write(LogLevel.Info, string.Format(Strings.LogServerCreated, directory));
    }

    // Solo se llama después de que el usuario haya aceptado el EULA.
    private static void WriteEula(string directory) =>
        File.WriteAllText(Path.Combine(directory, "eula.txt"), "eula=true" + Environment.NewLine);

    private static void WriteProperties(string directory, MinecraftVersion version, GameSettings game)
    {
        var usesNumbers = Version.Parse(version.Minecraft) < NamedValuesSince;

        // El índice dentro de cada lista es el número que esperan las versiones antiguas.
        var gameMode = usesNumbers ? GameOptions.GameModes.IndexOf(game.GameMode).ToString() : game.GameMode;
        var difficulty = usesNumbers ? GameOptions.Difficulties.IndexOf(game.Difficulty).ToString() : game.Difficulty;

        // El servidor completa por su cuenta las propiedades que no aparecen aquí.
        string[] lines =
        [
            $"max-players={game.MaxPlayers}",
            $"gamemode={gameMode}",
            $"difficulty={difficulty}",
            $"server-port={game.Port}",
            $"online-mode={(game.OnlineMode ? "true" : "false")}"
        ];

        File.WriteAllLines(Path.Combine(directory, ServerProperties.FileName), lines);
    }

    private static void WriteStartScript(string directory, string javaExecutable, string jarName, LaunchSettings launch)
    {
        // Ruta relativa: la carpeta del proyecto se puede mover sin romper los servidores.
        var java = Path.GetRelativePath(directory, javaExecutable);

        string[] lines =
        [
            "@echo off",
            "cd /d \"%~dp0\"",
            $"\"{java}\" -Xms{launch.RamGb}G -Xmx{launch.RamGb}G -jar {jarName} nogui",
            "pause"
        ];

        File.WriteAllLines(Path.Combine(directory, ServerLauncher.StartScript), lines);
    }
}
