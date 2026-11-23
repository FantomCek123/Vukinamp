using System.Collections.Immutable;
using VukinamP.Core.Tracks;
using VukinamP.Sources.FileSearch.Matching;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Filter plejliste: pesme čiji naziv, kakav se vidi u listi ("Izvođač - Naslov", a bez oznaka ime fajla), sadrži
/// ceo ukucani tekst. Razmaci se računaju strogo (odluka korisnika posle koraka 31b): "all " nalazi samo "all" iza
/// koga je razmak. Ne razlikuju se velika i mala slova ni kvačice ("cevapi" nalazi "Ćevapi", "dorde" nalazi
/// "Đorđe"). Filter samo skriva redove; plejlista se ne menja.
/// </summary>
public static class PlaylistFilter
{
    /// <summary>Da li filter nešto skriva (tekst nije prazan; i sam razmak je filter).</summary>
    public static bool IsActive(string? text) => !string.IsNullOrEmpty(text);

    /// <summary>Pesme koje odgovaraju filteru, redom kao u plejlisti; prazan filter vraća isti niz.</summary>
    public static ImmutableArray<Track> Apply(ImmutableArray<Track> tracks, string? text)
    {
        if (!IsActive(text))
        {
            return tracks;
        }

        var folded = Fold(text!);
        return [.. tracks.Where(track => MatchesFolded(track, folded))];
    }

    /// <summary>Da li pesma odgovara filteru.</summary>
    public static bool Matches(Track track, string? text)
    {
        ArgumentNullException.ThrowIfNull(track);

        return !IsActive(text) || MatchesFolded(track, Fold(text!));
    }

    private static bool MatchesFolded(Track track, string foldedText) =>
        Fold(TrackRowText.GetName(track)).Contains(foldedText, StringComparison.Ordinal);

    private static string Fold(string text) => TextFolding.Fold(text, matchCase: false, matchDiacritics: false);
}
