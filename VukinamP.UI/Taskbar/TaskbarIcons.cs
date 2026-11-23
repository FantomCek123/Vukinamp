using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace VukinamP.UI.Taskbar;

/// <summary>
/// Znakovi za dugmad pregleda na traci zadataka, nacrtani vektorski za veličinu ikone (DPI). Boja prati temu Windowsa:
/// pregled je svetao u svetloj temi, pa je znak taman, i obrnuto.
/// </summary>
public static class TaskbarIcons
{
    // Znakovi su opisani u kvadratu od 16 jedinica.
    private const float GlyphUnits = 16f;

    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string LightThemeValue = "SystemUsesLightTheme";

    public static Color DarkThemeGlyph { get; } = Color.FromArgb(0xF2, 0xF2, 0xF2);

    public static Color LightThemeGlyph { get; } = Color.FromArgb(0x20, 0x20, 0x20);

    /// <summary>Boja znaka za trenutnu temu Windowsa (bez podatka: tamna tema, podrazumevana za traku zadataka).</summary>
    public static Color GetGlyphColor()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue(LightThemeValue) is int light && light != 0 ? LightThemeGlyph : DarkThemeGlyph;
    }

    /// <summary>Nova slika znaka (32-bitna, providna pozadina); pozivalac je zatvara.</summary>
    public static Bitmap Draw(TaskbarGlyph glyph, int size, Color color)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

        var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);
        graphics.ScaleTransform(size / GlyphUnits, size / GlyphUnits);

        using var brush = new SolidBrush(color);
        switch (glyph)
        {
            case TaskbarGlyph.Previous:
                graphics.FillRectangle(brush, 2.5f, 3f, 2f, 10f);
                graphics.FillPolygon(brush, new PointF[] { new(13.5f, 3f), new(13.5f, 13f), new(5f, 8f) });
                break;
            case TaskbarGlyph.Play:
                graphics.FillPolygon(brush, new PointF[] { new(4f, 2.5f), new(4f, 13.5f), new(13f, 8f) });
                break;
            case TaskbarGlyph.Pause:
                graphics.FillRectangle(brush, 3.5f, 3f, 3.5f, 10f);
                graphics.FillRectangle(brush, 9f, 3f, 3.5f, 10f);
                break;
            case TaskbarGlyph.Next:
                graphics.FillPolygon(brush, new PointF[] { new(2.5f, 3f), new(2.5f, 13f), new(11f, 8f) });
                graphics.FillRectangle(brush, 11.5f, 3f, 2f, 10f);
                break;
            default:
                bitmap.Dispose();
                throw new ArgumentOutOfRangeException(nameof(glyph), glyph, "Nepoznat znak.");
        }

        return bitmap;
    }
}
