using System.Collections.Immutable;
using VuknamP.Core.Tracks;
using VuknamP.Sources.FileSearch.Matching;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Filter plejliste: pesme čiji naslov ili izvođač sadrži sve reči iz polja filtera, bez razlike velikih i malih slova
/// i bez kvačica ("cevapi" nalazi "Ćevapi", "dorde" nalazi "Đorđe"), kao pretraga fajlova. Pesma bez naslova se traži
/// po imenu fajla. Filter samo skriva redove; plejlista se ne menja.
/// </summary>
public static class PlaylistFilter
{
    private static readonly char[] Separators = [' ', '\t'];

    /// <summary>Da li filter nešto skriva (tekst nije prazan).</summary>
    public static bool IsActive(string? text) => !string.IsNullOrWhiteSpace(text);

    /// <summary>Pesme koje odgovaraju filteru, redom kao u plejlisti; prazan filter vraća isti niz.</summary>
    public static ImmutableArray<Track> Apply(ImmutableArray<Track> tracks, string? text)
    {
        if (!IsActive(text))
        {
            return tracks;
        }

        var terms = Fold(text!).Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        return [.. tracks.Where(track => Matches(track, terms))];
    }

    /// <summary>Da li pesma odgovara filteru.</summary>
    public static bool Matches(Track track, string? text)
    {
        ArgumentNullException.ThrowIfNull(track);

        return !IsActive(text) || Matches(track, Fold(text!).Split(Separators, StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool Matches(Track track, string[] terms)
    {
        var haystack = Fold(track.Artist + "\n" + track.DisplayTitle);
        foreach (var term in terms)
        {
            if (!haystack.Contains(term, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static string Fold(string text) => TextFolding.Fold(text, matchCase: false, matchDiacritics: false);
}
