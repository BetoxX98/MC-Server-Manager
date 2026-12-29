using System.Text.Json;

namespace McServerManager.Core;

public static class VersionCatalog
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        // Si al JSON le falta un campo o viene a null, falla al cargar y no a mitad del proceso.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static IReadOnlyList<MinecraftVersion> Load(string file) =>
        Read(file) is { Versions.Count: > 0 } catalog
            ? catalog.Versions
            : throw new InvalidDataException(string.Format(Strings.NoVersions, file));

    public static BoreRelease LoadBore(string file) =>
        Read(file)?.Bore ?? throw new InvalidDataException(string.Format(Strings.NoBoreRelease, file));

    private static VersionCatalogFile? Read(string file)
    {
        using var stream = File.OpenRead(file);
        return JsonSerializer.Deserialize<VersionCatalogFile>(stream, Options);
    }
}
