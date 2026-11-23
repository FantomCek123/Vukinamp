using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Importing;
using VukinamP.Sources.YtDlp;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// YouTube link: video daje jednu pesmu, a plejlista sve svoje dostupne videe (brzo nabrajanje,
/// <c>--flat-playlist</c>). Naslov, izvođač i trajanje stižu odmah od yt-dlp-a i čuvaju se u #EXTINF, pa ih kasnije
/// ne treba tražiti ponovo. Ništa se ne skida; zvuk skida resolver kad pesma dođe na red. Neuspesi su u rezultatu:
/// uklonjen ili privatan video je <see cref="TrackImportProblem.NotFound"/>, "nisi bot"
/// <see cref="TrackImportProblem.SignInRequired"/>, a mreža i alat <see cref="TrackImportProblem.Unavailable"/>.
/// </summary>
public sealed partial class YouTubeTrackImporter : ITrackImporter
{
    /// <summary>Najduže čitanje jednog videa (pun upit, sa rešavanjem JavaScript izazova).</summary>
    public static readonly TimeSpan VideoTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Najduže nabrajanje plejliste (velike plejliste se čitaju u stranama).</summary>
    public static readonly TimeSpan PlaylistTimeout = TimeSpan.FromMinutes(5);

    private readonly IYtDlp _ytDlp;
    private readonly Func<YouTubePlaylistLinkMode> _getPlaylistLinkMode;
    private readonly YouTubeAudioCache? _cache;
    private readonly ILogger _logger;

    /// <param name="getPlaylistLinkMode">Podešavanje <c>youtube.playlistLink</c>; čita se pri svakom uvozu.</param>
    /// <param name="cache">
    /// Keš u koji se čuvaju pročitani podaci o videu, da skidanje odmah posle uvoza ne pita YouTube ponovo (oko 7 s
    /// manje); null: ne čuvaju se.
    /// </param>
    public YouTubeTrackImporter(
        IYtDlp ytDlp,
        Func<YouTubePlaylistLinkMode> getPlaylistLinkMode,
        YouTubeAudioCache? cache = null,
        ILogger<YouTubeTrackImporter>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(ytDlp);
        ArgumentNullException.ThrowIfNull(getPlaylistLinkMode);

        _ytDlp = ytDlp;
        _getPlaylistLinkMode = getPlaylistLinkMode;
        _cache = cache;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public bool CanImport(string source) => YouTubeLink.TryParse(source, out _);

    public async Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (!YouTubeLink.TryParse(source, out var link))
        {
            return TrackImportResult.Failed(source, TrackImportProblem.Unsupported);
        }

        var importPlaylist = link.PlaylistId is not null
            && (link.Video is null || _getPlaylistLinkMode() == YouTubePlaylistLinkMode.WholePlaylist);

        string[] arguments = importPlaylist
            ? ["-J", "--flat-playlist", "--", link.Url.AbsoluteUri]
            : ["-J", "--no-playlist", "--", link.Video!.WatchUrl.AbsoluteUri];

        try
        {
            var json = await _ytDlp.RunAsync(arguments, importPlaylist ? PlaylistTimeout : VideoTimeout, cancellationToken).ConfigureAwait(false);
            var tracks = YtDlpTrackReader.Read(json);
            if (!importPlaylist && _cache is not null && tracks is [{ Location: VukinamP.Core.Media.YouTubeLocation video }])
            {
                // Pun odgovor za jedan video sadrži i linkove za stream; skidanje ih koristi umesto novog upita.
                _cache.SaveInfo(video.VideoId, json);
            }

            LogImported(_logger, tracks.Count, source);
            return TrackImportResult.FromTracks(tracks);
        }
        catch (YtDlpException exception)
        {
            LogFailed(_logger, source, exception.Kind, exception.Message);
            return TrackImportResult.Failed(source, ToProblem(exception.Kind), exception.Message);
        }
        catch (JsonException exception)
        {
            LogUnreadable(_logger, source, exception);
            return TrackImportResult.Failed(source, TrackImportProblem.Unreadable, exception.Message);
        }
    }

    private static TrackImportProblem ToProblem(YtDlpErrorKind kind) => kind switch
    {
        YtDlpErrorKind.Unavailable => TrackImportProblem.NotFound,
        YtDlpErrorKind.BotCheck => TrackImportProblem.SignInRequired,
        _ => TrackImportProblem.Unavailable,
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Sa YouTube-a je uvezeno {Count} pesama ({Source}).")]
    private static partial void LogImported(ILogger logger, int count, string source);

    [LoggerMessage(Level = LogLevel.Information, Message = "YouTube link {Source} nije uvezen ({Kind}): {Message}")]
    private static partial void LogFailed(ILogger logger, string source, YtDlpErrorKind kind, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Izlaz yt-dlp-a za {Source} ne može da se pročita.")]
    private static partial void LogUnreadable(ILogger logger, string source, Exception exception);
}
