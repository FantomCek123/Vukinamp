using System.Globalization;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// Napredak skidanja iz izlaza yt-dlp-a. yt-dlp ga ispisuje po šablonu (<see cref="Template"/>, uz <c>--newline</c>),
/// red po red: oznaka, skinuti bajtovi, ukupna veličina i procena ukupne veličine ("NA" kad se ne zna).
/// </summary>
public static class YtDlpProgress
{
    /// <summary>Početak reda sa napretkom; ostali redovi izlaza se preskaču.</summary>
    public const string Marker = "[vukinamp-progress]";

    /// <summary>Vrednost za <c>--progress-template</c>.</summary>
    public const string Template =
        "download:" + Marker + " %(progress.downloaded_bytes)s %(progress.total_bytes)s %(progress.total_bytes_estimate)s";

    /// <summary>Skinuti deo (0–1) iz reda napretka; false kad red nije napredak ili veličina nije poznata.</summary>
    public static bool TryParse(string line, out double fraction)
    {
        fraction = 0;
        if (line is null || !line.StartsWith(Marker, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = line[Marker.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !TryNumber(parts[0], out var downloaded))
        {
            return false;
        }

        var total = TryNumber(parts[1], out var exact) ? exact
            : parts.Length > 2 && TryNumber(parts[2], out var estimate) ? estimate
            : 0;
        if (total <= 0)
        {
            return false;
        }

        fraction = Math.Clamp(downloaded / total, 0, 1);
        return true;
    }

    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0 && double.IsFinite(value);
}
