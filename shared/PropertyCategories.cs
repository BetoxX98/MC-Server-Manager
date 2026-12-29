namespace McServerManager.Core;

public enum PropertyCategory
{
    General,
    Gameplay,
    World,
    Performance,
    Network,
    RemoteAccess,
    ResourcePack,
    Other
}

/// <summary>Agrupa las claves de server.properties para mostrarlas por secciones.</summary>
public static class PropertyCategories
{
    private static readonly (PropertyCategory Category, string[] Keys)[] Groups =
    [
        (PropertyCategory.General,
        [
            "motd", "max-players", "online-mode", "white-list", "enforce-whitelist", "enforce-secure-profile",
            "player-idle-timeout", "hide-online-players", "op-permission-level", "function-permission-level",
            "broadcast-console-to-ops", "log-ips", "enable-code-of-conduct"
        ]),
        (PropertyCategory.Gameplay,
        [
            "gamemode", "force-gamemode", "difficulty", "hardcore", "pvp", "allow-flight", "spawn-protection",
            "enable-command-block", "spawn-animals", "spawn-monsters", "spawn-npcs"
        ]),
        (PropertyCategory.World,
        [
            "level-name", "level-seed", "level-type", "generator-settings", "generate-structures", "allow-nether",
            "max-world-size", "max-build-height", "initial-enabled-packs", "initial-disabled-packs"
        ]),
        (PropertyCategory.Performance,
        [
            "view-distance", "simulation-distance", "entity-broadcast-range-percentage", "max-tick-time",
            "max-chained-neighbor-updates", "sync-chunk-writes", "region-file-compression", "use-native-transport",
            "pause-when-empty-seconds"
        ]),
        (PropertyCategory.Network,
        [
            "server-ip", "server-port", "network-compression-threshold", "rate-limit", "enable-status",
            "prevent-proxy-connections", "accepts-transfers", "enable-query", "query.port", "status-heartbeat-interval"
        ]),
        (PropertyCategory.RemoteAccess,
        [
            "enable-rcon", "rcon.port", "rcon.password", "broadcast-rcon-to-ops", "enable-jmx-monitoring"
        ]),
        (PropertyCategory.ResourcePack,
        [
            "resource-pack", "resource-pack-id", "resource-pack-prompt", "resource-pack-sha1", "require-resource-pack"
        ])
    ];

    public static PropertyCategory Of(string key)
    {
        if (key.StartsWith("management-server-", StringComparison.Ordinal))
            return PropertyCategory.RemoteAccess;

        foreach (var (category, keys) in Groups)
        {
            if (keys.Contains(key))
                return category;
        }

        return PropertyCategory.Other;
    }
}
