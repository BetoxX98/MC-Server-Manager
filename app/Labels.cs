using McServerManager.Core;

namespace McServerManager.App;

/// <summary>El texto que se muestra para los valores que se guardan tal cual en los ficheros.</summary>
internal static class Labels
{
    // En el mismo orden que GameOptions.GameModes y GameOptions.Difficulties.
    public static List<string> GameModes() =>
        [Strings.GameModeSurvival, Strings.GameModeCreative, Strings.GameModeAdventure, Strings.GameModeSpectator];

    public static List<string> Difficulties() =>
        [Strings.DifficultyPeaceful, Strings.DifficultyEasy, Strings.DifficultyNormal, Strings.DifficultyHard];

    public static string Category(PropertyCategory category) => category switch
    {
        PropertyCategory.General => Strings.CategoryGeneral,
        PropertyCategory.Gameplay => Strings.CategoryGameplay,
        PropertyCategory.World => Strings.CategoryWorld,
        PropertyCategory.Performance => Strings.CategoryPerformance,
        PropertyCategory.Network => Strings.CategoryNetwork,
        PropertyCategory.RemoteAccess => Strings.CategoryRemoteAccess,
        PropertyCategory.ResourcePack => Strings.CategoryResourcePack,
        _ => Strings.CategoryOther
    };
}
