namespace VukinamP.UI.Instances;

/// <summary>
/// Poruka koju druga instanca šalje prvoj: zaglavlje sa verzijom, pa po jedan izvor (putanja ili link) u redu.
/// Poruka bez izvora znači samo "izdigni prozor".
/// </summary>
public static class InstanceMessage
{
    /// <summary>Prvi red poruke; nova verzija formata menja broj, pa stara instanca odbacuje poruku koju ne razume.</summary>
    public const string Header = "VukinamP-open/1";

    /// <summary>Najduža poruka koja se prihvata (u znakovima); komandna linija Windowsa je i tako kraća od 32.768.</summary>
    public const int MaxLength = 1 << 22;

    /// <summary>Najviše izvora u jednoj poruci; višak se odbacuje.</summary>
    public const int MaxSources = 10_000;

    private static readonly char[] LineBreaks = ['\r', '\n'];

    public static string Encode(IReadOnlyList<string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        // Putanja ili link ne mogu da sadrže prelom reda; takav izvor bi pokvario poruku, pa se izostavlja.
        var lines = sources
            .Where(source => !string.IsNullOrWhiteSpace(source) && source.IndexOfAny(LineBreaks) < 0)
            .Take(MaxSources);
        return string.Join('\n', [Header, .. lines]);
    }

    /// <summary>Izvori iz poruke, ili null kad poruka nije u ovom formatu (drugi program, druga verzija).</summary>
    public static IReadOnlyList<string>? Decode(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var lines = message.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0 || !string.Equals(lines[0], Header, StringComparison.Ordinal))
        {
            return null;
        }

        return [.. lines.Skip(1).Take(MaxSources)];
    }
}
