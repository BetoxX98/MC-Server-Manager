// Adaptado de TrayBuddy (https://github.com/davidsalced0/TrayBuddy), con permiso de su autor.

using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace McServerManager.App;

/// <summary>El deslizamiento corto con fundido al cambiar de página.</summary>
internal static class ViewTransition
{
    private const float Distance = 32f;

    /// <param name="element">Lo que entra.</param>
    /// <param name="forward">True al profundizar (entra por la derecha), false al volver.</param>
    public static void SlideIn(UIElement element, bool forward)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));

        var slide = compositor.CreateVector3KeyFrameAnimation();
        slide.InsertKeyFrame(0f, new Vector3(forward ? Distance : -Distance, 0f, 0f));
        slide.InsertKeyFrame(1f, Vector3.Zero, easing);
        slide.Duration = TimeSpan.FromMilliseconds(220);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, easing);
        fade.Duration = TimeSpan.FromMilliseconds(180);

        visual.StartAnimation("Translation", slide);
        visual.StartAnimation("Opacity", fade);
    }
}
