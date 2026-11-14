using VuknamP.Video.Settings;

namespace VuknamP.UI.VideoWindow;

/// <summary>
/// Geometrija prozora "Video" (čiste funkcije): gde je slika u prozoru, odnos stranica, veličina prozora po veličini
/// videa (Normal, Half, Double size) i gde se prozor prvi put otvara.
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

    /// <summary>Odnos stranica za veličinu prozora: kao za crtanje, a uz "Stretch" iz fajla.</summary>
    public static double GetSizingAspect(VideoAspectRatio mode, double fileAspect) =>
        mode == VideoAspectRatio.Stretch ? fileAspect : GetDisplayAspect(mode, fileAspect);

    /// <summary>Sledeći odnos stranica za taster A: Auto, 16:9, 4:3, Stretch, pa opet Auto.</summary>
    public static VideoAspectRatio Next(VideoAspectRatio mode) => mode switch
    {
        VideoAspectRatio.Auto => VideoAspectRatio.Wide,
        VideoAspectRatio.Wide => VideoAspectRatio.Standard,
        VideoAspectRatio.Standard => VideoAspectRatio.Stretch,
        _ => VideoAspectRatio.Auto,
    };

    /// <summary>
    /// Veličina slike (pikseli ekrana) za uvećanje <paramref name="scale"/> (1 Normal, 0,5 Half, 2 Double): visina
    /// slike iz fajla puta uvećanje, a širina po odnosu stranica <paramref name="aspect"/> (bez njega po fajlu).
    /// </summary>
    public static Size GetVideoSize(Size frame, double aspect, double scale)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || !double.IsFinite(scale) || scale <= 0)
        {
            return Size.Empty;
        }

        var ratio = double.IsFinite(aspect) && aspect > 0 ? aspect : (double)frame.Width / frame.Height;
        var height = frame.Height * scale;
        return new Size(Math.Max(1, (int)Math.Round(height * ratio)), Math.Max(1, (int)Math.Round(height)));
    }

    /// <summary>
    /// Veličina unutrašnjosti prozora za sliku <paramref name="video"/> uz okvir visine <paramref name="chromeHeight"/>:
    /// prozor koji ne staje u <paramref name="maximum"/> se smanjuje uz isti odnos stranica slike, a nikad nije manji od
    /// <paramref name="minimum"/>.
    /// </summary>
    public static Size GetClientSize(Size video, int chromeHeight, Size maximum, Size minimum)
    {
        if (video.Width <= 0 || video.Height <= 0)
        {
            return minimum;
        }

        double width = video.Width;
        double height = video.Height;
        var maxVideoHeight = maximum.Height - chromeHeight;
        if (maximum.Width > 0 && width > maximum.Width)
        {
            height *= maximum.Width / width;
            width = maximum.Width;
        }

        if (maxVideoHeight > 0 && height > maxVideoHeight)
        {
            width *= maxVideoHeight / height;
            height = maxVideoHeight;
        }

        return new Size(
            Math.Max(minimum.Width, (int)Math.Round(width)),
            Math.Max(minimum.Height, (int)Math.Round(height) + chromeHeight));
    }

    /// <summary>Pomera prozor najmanje moguće da ceo stane u radnu površinu (veći od nje ostaje u gornjem levom uglu).</summary>
    public static Point KeepInside(Rectangle bounds, Rectangle workingArea) => new(
        Math.Clamp(bounds.X, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - bounds.Width)),
        Math.Clamp(bounds.Y, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - bounds.Height)));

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
