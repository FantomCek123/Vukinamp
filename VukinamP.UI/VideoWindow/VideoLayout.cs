using VukinamP.Video.Settings;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Geometrija prozora "Video" (čiste funkcije): gde je slika u prozoru, odnos stranica i gde se prozor prvi put otvara.
/// </summary>
public static class VideoLayout
{
    private const double WideAspect = 16.0 / 9;
    private const double StandardAspect = 4.0 / 3;

    /// <summary>
    /// Najveći pravougaonik odnosa stranica <paramref name="aspectRatio"/> (širina / visina) koji staje u
    /// <paramref name="area"/>, centriran; ostatak su crne trake. Neispravan odnos (i nula, "Stretch"): cela površina.
    /// </summary>
    public static Rectangle Fit(Rectangle area, double aspectRatio)
    {
        if (area.Width <= 0 || area.Height <= 0 || !double.IsFinite(aspectRatio) || aspectRatio <= 0)
        {
            return area;
        }

        var width = area.Width;
        var height = (int)Math.Round(width / aspectRatio);
        if (height > area.Height)
        {
            height = area.Height;
            width = (int)Math.Round(height * aspectRatio);
        }

        width = Math.Clamp(width, 1, area.Width);
        height = Math.Clamp(height, 1, area.Height);
        return new Rectangle(
            area.Left + ((area.Width - width) / 2),
            area.Top + ((area.Height - height) / 2),
            width,
            height);
    }

    /// <summary>
    /// Odnos stranica za crtanje: iz fajla (Auto), 16:9, 4:3, ili nula za "Stretch" (slika popunjava prostor, vidi
    /// <see cref="Fit"/>).
    /// </summary>
    public static double GetDisplayAspect(VideoAspectRatio mode, double fileAspect) => mode switch
    {
        VideoAspectRatio.Wide => WideAspect,
        VideoAspectRatio.Standard => StandardAspect,
        VideoAspectRatio.Stretch => 0,
        _ => fileAspect,
    };

    /// <summary>Sledeći odnos stranica za taster A: Auto, 16:9, 4:3, Stretch, pa opet Auto.</summary>
    public static VideoAspectRatio Next(VideoAspectRatio mode) => mode switch
    {
        VideoAspectRatio.Auto => VideoAspectRatio.Wide,
        VideoAspectRatio.Wide => VideoAspectRatio.Standard,
        VideoAspectRatio.Standard => VideoAspectRatio.Stretch,
        _ => VideoAspectRatio.Auto,
    };

    /// <summary>
    /// Mesto prozora veličine <paramref name="size"/> pri prvom otvaranju: desno od glavnog prozora, poravnat sa njegovim
    /// vrhom; ako tu ne staje, levo od njega; uvek unutar radne površine.
    /// </summary>
    public static Point PlaceNextTo(Rectangle owner, Size size, Rectangle workingArea)
    {
        var x = owner.Right;
        if (x + size.Width > workingArea.Right && owner.Left - size.Width >= workingArea.Left)
        {
            x = owner.Left - size.Width;
        }

        return new Point(
            Math.Clamp(x, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - size.Width)),
            Math.Clamp(owner.Top, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - size.Height)));
    }
}
