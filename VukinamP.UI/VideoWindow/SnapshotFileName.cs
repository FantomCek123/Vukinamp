using System.Globalization;
using System.Text;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Ime fajla snimka slike: "VukinamP 2026-11-14 21-05-33 Izvođač - Naslov.png", bez znakova koje Windows ne dozvoljava
/// u imenu fajla; naziv pesme se skraćuje da putanja ne bude predugačka.
/// </summary>
public static class SnapshotFileName
{
    public const string Extension = ".png";
    public const string FolderName = "VukinamP";

    private const string Prefix = "VukinamP ";
    private const string TimeFormat = "yyyy-MM-dd HH-mm-ss";
    private const int MaxNameLength = 80;
    private const char Replacement = '_';

    public static string Create(string trackName, DateTime time)
    {
        ArgumentNullException.ThrowIfNull(trackName);

        var stamp = time.ToString(TimeFormat, CultureInfo.InvariantCulture);
        var name = Clean(trackName);
        return name.Length == 0 ? Prefix + stamp + Extension : Prefix + stamp + " " + name + Extension;
    }

    /// <summary>Prva slobodna putanja u <paramref name="folder"/>: ime, pa "ime (2)", "ime (3)"…</summary>
    public static string GetFreePath(string folder, string fileName, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(exists);

        var path = Path.Combine(folder, fileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var number = 2; exists(path); number++)
        {
            path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{stem} ({number}){extension}"));
        }

        return path;
    }

    /// <summary>Tekst kao ime fajla: nedozvoljeni znakovi postaju "_", skraćen, bez tačke i razmaka na kraju.</summary>
    public static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return CleanText(text);
    }

    private static string CleanText(string text)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(Math.Min(text.Length, MaxNameLength));
        foreach (var character in text)
        {
            if (builder.Length >= MaxNameLength)
            {
                break;
            }

            builder.Append(Array.IndexOf(invalid, character) >= 0 || char.IsControl(character) ? Replacement : character);
        }

        // Windows ne dozvoljava tačku ni razmak na kraju imena.
        return builder.ToString().Trim().TrimEnd('.').Trim();
    }
}
