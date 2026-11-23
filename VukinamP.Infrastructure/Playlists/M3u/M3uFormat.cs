using System.Text;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>Konstante M3U formata koje dele čitač i pisač.</summary>
public static class M3uFormat
{
    public const string Header = "#EXTM3U";

    public const string ExtInfPrefix = "#EXTINF:";

    public const string PlaylistNamePrefix = "#PLAYLIST:";

    public const char CommentPrefix = '#';

    /// <summary>
    /// Mesto pesme u prvobitnom redosledu (pre sortiranja), samo za sortirane plejliste. Drugi plejeri ga preskaču kao
    /// komentar.
    /// </summary>
    public const string AddedPositionPrefix = "#VUKINAMP-ADDED:";

    /// <summary>Isti podatak iz plejlista sačuvanih dok se program zvao VuknamP; samo se čita.</summary>
    public const string LegacyAddedPositionPrefix = "#VUKNAMP-ADDED:";

    /// <summary>Odvaja trajanje (i atribute) od naslova u #EXTINF redu.</summary>
    public const char ExtInfTitleSeparator = ',';

    /// <summary>Naslov u #EXTINF redu je u obliku "Izvođač - Naslov".</summary>
    public const string ArtistTitleSeparator = " - ";

    public const int UnknownDurationSeconds = -1;

    public const string LineEnding = "\r\n";

    public const string Extension = ".m3u";

    public const string Utf8Extension = ".m3u8";

    public static IReadOnlyList<string> Extensions { get; } = [Extension, Utf8Extension];

    /// <summary>UTF-8 bez BOM-a: neki stari plejeri ne prepoznaju #EXTM3U ako je ispred BOM.</summary>
    public static Encoding WriteEncoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
