using System.Drawing;

namespace VukinamP.UI.Settings;

/// <summary>Izgled titlova za crtanje: font, veličina (procenat osnovne), boja, obrub, senka, pozadina i podizanje.</summary>
public sealed record SubtitleStyle(string FontFamily, int SizePercent, Color Color)
{
    public static SubtitleStyle Default { get; } = new(InstalledFonts.DefaultFamily, SubtitleSizeSetting.DefaultPercent, Color.White);

    public SubtitleOutline Outline { get; init; } = SubtitleOutline.Normal;

    public Color OutlineColor { get; init; } = Color.Black;

    public bool Shadow { get; init; }

    public bool Background { get; init; }

    /// <summary>Podignutost od dna slike, u pikselima na 96 DPI.</summary>
    public int RaisePixels { get; init; }
}