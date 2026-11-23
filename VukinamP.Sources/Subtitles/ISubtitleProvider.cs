namespace VukinamP.Sources.Subtitles;

/// <summary>Servis na internetu sa titlovima ili tekstovima pesama.</summary>
public interface ISubtitleProvider
{
    /// <summary>Ime za meni i spisak rezultata (npr. "OpenSubtitles.org").</summary>
    string Name { get; }

    /// <summary>Servis ima tekstove pesama (sa vremenom), ne titlove filmova.</summary>
    bool IsForLyrics { get; }

    /// <summary>Traži titlove; baca <see cref="SubtitleServiceException"/> kad servis ne radi ili ne odgovara.</summary>
    Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(SubtitleSearchRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sadržaj fajla titlova (raspakovan); baca <see cref="SubtitleServiceException"/> kad ne uspe.</summary>
    Task<byte[]> DownloadAsync(SubtitleSearchResult result, CancellationToken cancellationToken = default);
}
