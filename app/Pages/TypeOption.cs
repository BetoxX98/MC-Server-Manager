using McServerManager.Core;

namespace McServerManager.App.Pages;

/// <summary>Un tipo de servidor en el desplegable, con su icono (en Assets, con su mismo nombre).</summary>
public sealed record TypeOption(ServerType Type)
{
    public string Name => Type.ToString();

    public string Icon => $"ms-appx:///Assets/{Name.ToLowerInvariant()}.png";
}
