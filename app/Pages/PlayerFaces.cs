using System.Runtime.InteropServices.WindowsRuntime;
using McServerManager.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace McServerManager.App.Pages;

/// <summary>La cara de cada jugador, recortada de su skin. Se descarga una vez por sesión.</summary>
internal static class PlayerFaces
{
    private const int FaceSize = 8;
    private const int Scale = 8;

    private static readonly Dictionary<string, Task<ImageSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Task<ImageSource?> GetAsync(string playerName) =>
        Cache.TryGetValue(playerName, out var face) ? face : Cache[playerName] = LoadAsync(playerName);

    private static async Task<ImageSource?> LoadAsync(string playerName)
    {
        if (await PlayerSkins.DownloadAsync(playerName) is not { } png)
            return null;

        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(stream);
        var data = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);

        var face = Compose(data.DetachPixelData(), (int)decoder.PixelWidth, (int)decoder.PixelHeight);
        var bitmap = new WriteableBitmap(FaceSize * Scale, FaceSize * Scale);
        face.CopyTo(bitmap.PixelBuffer);
        return bitmap;
    }

    /// <summary>La cara con la capa del gorro encima, ampliada sin suavizar.</summary>
    private static byte[] Compose(byte[] skin, int width, int height)
    {
        const int size = FaceSize * Scale;
        var result = new byte[size * size * 4];
        var hasHat = height > 32 || HatHasTransparency(skin, width);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var face = Offset(8 + (x / Scale), 8 + (y / Scale), width);
                var hat = Offset(40 + (x / Scale), 8 + (y / Scale), width);
                var source = hasHat && skin[hat + 3] > 0 ? hat : face;
                skin.AsSpan(source, 4).CopyTo(result.AsSpan(((y * size) + x) * 4));
            }
        }

        return result;
    }

    // En las skins antiguas, un gorro totalmente opaco es relleno y el juego no lo pinta.
    private static bool HatHasTransparency(byte[] skin, int width) =>
        Enumerable.Range(0, FaceSize * FaceSize)
            .Any(i => skin[Offset(40 + (i % FaceSize), 8 + (i / FaceSize), width) + 3] < 255);

    private static int Offset(int x, int y, int width) => ((y * width) + x) * 4;
}
