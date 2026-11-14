namespace VuknamP.UI.VideoWindow;

/// <summary>Geometrija prozora "Video": gde je slika u prozoru i gde se prozor prvi put otvara.</summary>
public static class VideoLayout
{
    /// <summary>
    /// Najveći pravougaonik odnosa stranica <paramref name="aspectRatio"/> (širina / visina) koji staje u
    /// <paramref name="area"/>, centriran; ostatak su crne trake. Neispravan odnos: cela površina.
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
