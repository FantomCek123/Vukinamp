using Microsoft.Extensions.Logging;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Pretraga titlova i tekstova pesama na internetu, kao "Check for subtitles online" u BS.Playeru: pita izabrane servise
/// u isto vreme, spaja rezultate (najbolji prvi) i skida izabrani.
/// </summary>
/// <remarks>
/// Redosled rezultata: prvo titlovi za baš ovaj fajl (otisak) ili tekst iste dužine, pa po redu jezika iz podešavanja,
/// pa najviše puta skinuti. Servis koji ne radi ne kvari ostale: njegovo ime i razlog idu u
/// <see cref="SubtitleSearchOutcome.Failures"/> i u log.
/// </remarks>
public sealed partial class SubtitleSearchService : IDisposable
{
    /// <summary>Najduže čekanje na jedan odgovor servisa.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    // Opšte ime klijenta, bez podataka o korisniku.
    private const string UserAgent = "VukinamP";

    private readonly HttpClient? _ownedClient;
    private readonly ILogger _logger;

    public SubtitleSearchService(IReadOnlyList<ISubtitleProvider> providers, ILogger<SubtitleSearchService>? logger = null)
        : this(providers, ownedClient: null, logger)
    {
    }

    private SubtitleSearchService(IReadOnlyList<ISubtitleProvider> providers, HttpClient? ownedClient, ILogger? logger)
    {
        ArgumentNullException.ThrowIfNull(providers);
        Providers = providers;
        _ownedClient = ownedClient;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    }

    /// <summary>Servisi po redu za meni: titlovi filmova, pa tekstovi pesama.</summary>
    public IReadOnlyList<ISubtitleProvider> Providers { get; }

    /// <summary>OpenSubtitles.org, bsplayer-subtitles.com i lrclib.net sa zajedničkim HTTP klijentom.</summary>
    public static SubtitleSearchService CreateDefault(ILogger<SubtitleSearchService>? logger = null)
    {
        var client = new HttpClient { Timeout = RequestTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return new SubtitleSearchService(
            [new OpenSubtitlesProvider(client), new BsPlayerSubtitlesProvider(client), new LrclibLyricsProvider(client)],
            client,
            logger);
    }

    /// <summary>Servisi za "All": tekstovi pesama za pesmu bez slike, inače titlovi filmova.</summary>
    public IReadOnlyList<ISubtitleProvider> GetProvidersFor(bool isSong) =>
        [.. Providers.Where(provider => provider.IsForLyrics == isSong)];

    /// <summary>
    /// Pita servise u isto vreme. Otisak fajla se računa ovde (van UI niti) ako zahtev ima fajl, a nema otisak.
    /// </summary>
    public async Task<SubtitleSearchOutcome> SearchAsync(
        SubtitleSearchRequest request,
        IReadOnlyList<ISubtitleProvider> providers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(providers);

        if (request.MovieHash is null && request.FilePath is { } path && providers.Any(provider => !provider.IsForLyrics))
        {
            var hash = await Task.Run(() => MovieHash.TryCompute(path), cancellationToken).ConfigureAwait(false);
            if (hash is { } value)
            {
                request = request with { MovieHash = value.Hash, FileSize = value.Size };
            }
        }

        var searches = providers.Select(provider => SearchOneAsync(provider, request, cancellationToken)).ToList();
        var outcomes = await Task.WhenAll(searches).ConfigureAwait(false);

        var results = outcomes.SelectMany(outcome => outcome.Results).ToList();
        var failures = outcomes.Where(outcome => outcome.Failure is not null).Select(outcome => (outcome.Provider, outcome.Failure!)).ToList();
        return new SubtitleSearchOutcome(Rank(results, request.Languages), failures);
    }

    /// <summary>Skida izabrani rezultat (raspakovan sadržaj fajla).</summary>
    public async Task<byte[]> DownloadAsync(SubtitleSearchResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        try
        {
            var content = await result.Provider.DownloadAsync(result, cancellationToken).ConfigureAwait(false);
            if (content.Length == 0)
            {
                throw new SubtitleServiceException("Skinut titl je prazan.");
            }

            return content;
        }
        catch (SubtitleServiceException exception)
        {
            LogDownloadFailed(_logger, result.Provider.Name, result.FileName, exception);
            throw;
        }
    }

    /// <summary>Najbolji prvi: tačno poklapanje, pa red jezika (nepoznat jezik na kraju), pa broj skidanja.</summary>
    public static IReadOnlyList<SubtitleSearchResult> Rank(IEnumerable<SubtitleSearchResult> results, IReadOnlyList<SubtitleLanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(languages);

        int LanguageRank(SubtitleSearchResult result)
        {
            var index = result.Language is { } language ? IndexOf(languages, language) : -1;
            return index < 0 ? int.MaxValue : index;
        }

        return
        [
            .. results
                .OrderByDescending(result => result.IsExactMatch)
                .ThenBy(LanguageRank)
                .ThenByDescending(result => result.Downloads),
        ];
    }

    public void Dispose() => _ownedClient?.Dispose();

    private async Task<(string Provider, IReadOnlyList<SubtitleSearchResult> Results, string? Failure)> SearchOneAsync(
        ISubtitleProvider provider,
        SubtitleSearchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var results = await provider.SearchAsync(request, cancellationToken).ConfigureAwait(false);
            LogSearched(_logger, provider.Name, results.Count);
            return (provider.Name, results, null);
        }
        catch (SubtitleServiceException exception)
        {
            LogSearchFailed(_logger, provider.Name, exception);
            return (provider.Name, [], exception.Message);
        }
    }

    private static int IndexOf(IReadOnlyList<SubtitleLanguage> languages, SubtitleLanguage language)
    {
        for (var index = 0; index < languages.Count; index++)
        {
            if (languages[index] == language)
            {
                return index;
            }
        }

        return -1;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Titlovi na internetu: {Provider} je našao {Count}.")]
    private static partial void LogSearched(ILogger logger, string provider, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Titlovi na internetu: {Provider} nije odgovorio.")]
    private static partial void LogSearchFailed(ILogger logger, string provider, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Titl {FileName} sa {Provider} nije skinut.")]
    private static partial void LogDownloadFailed(ILogger logger, string provider, string fileName, Exception exception);
}
