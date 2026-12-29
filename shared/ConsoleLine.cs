using System.Text.RegularExpressions;

namespace McServerManager.Core;

public enum ConsoleLevel
{
    Info,
    Warning,
    Error
}

public enum ConsoleMessage
{
    Normal,
    Warning,
    Error,
    Ready,
    Player,
    Detail
}

/// <summary>Una línea de la consola separada en sus partes, para que la interfaz las distinga.</summary>
public sealed partial record ConsoleLine(string Time, string Tag, ConsoleLevel Level, string Message, ConsoleMessage Kind)
{
    public static ConsoleLine Parse(string line)
    {
        var match = Modern().Match(line);

        if (!match.Success)
            match = Old().Match(line);

        // Sin prefijo: trazas de error, o detalle como la lista de mods de Fabric.
        if (!match.Success)
            return new("", "", ConsoleLevel.Info, line, StackTrace().IsMatch(line) ? ConsoleMessage.Error : ConsoleMessage.Detail);

        var level = match.Groups["level"].Value switch
        {
            "WARN" or "WARNING" => ConsoleLevel.Warning,
            "ERROR" or "FATAL" or "SEVERE" => ConsoleLevel.Error,
            _ => ConsoleLevel.Info
        };
        var message = match.Groups["message"].Value;
        var kind = level == ConsoleLevel.Error ? ConsoleMessage.Error
            : level == ConsoleLevel.Warning ? ConsoleMessage.Warning
            : message.StartsWith("Done (", StringComparison.Ordinal) ? ConsoleMessage.Ready
            : JoinOrLeave().IsMatch(message) ? ConsoleMessage.Player
            : ConsoleMessage.Normal;

        return new(match.Groups["time"].Value, match.Groups["tag"].Value, level, message, kind);
    }

    // [15:26:34] [Server thread/INFO]: mensaje
    [GeneratedRegex(@"^(?<time>\[\d\d:\d\d:\d\d\]) (?<tag>\[[^\]]*/(?<level>[A-Z]+)\](?: \([^)]*\))?:?) ?(?<message>.*)$")]
    private static partial Regex Modern();

    // 2013-01-01 12:00:00 [INFO] mensaje
    [GeneratedRegex(@"^(?<time>\d{4}-\d\d-\d\d \d\d:\d\d:\d\d) (?<tag>\[(?<level>[A-Z]+)\]) ?(?<message>.*)$")]
    private static partial Regex Old();

    [GeneratedRegex(@"^(\s+at |Caused by: |\S*(Exception|Error)\b)")]
    private static partial Regex StackTrace();

    [GeneratedRegex(@"^\w{1,16} (joined|left) the game$")]
    private static partial Regex JoinOrLeave();
}
