using System.Drawing;

namespace VuknamP.UI.Settings;

/// <summary>Izgled titlova za crtanje: font, veličina (procenat osnovne) i boja.</summary>
public sealed record SubtitleStyle(string FontFamily, int SizePercent, Color Color)
{
    public static SubtitleStyle Default { get; } = new(InstalledFonts.DefaultFamily, SubtitleSizeSetting.DefaultPercent, Color.White);
}
