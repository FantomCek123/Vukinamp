namespace VukinamP.Core.Media;

/// <summary>Gde je pesma koja se pre puštanja skida (YouTube); lokalne pesme su uvek <see cref="None"/>.</summary>
public enum MediaDownloadPhase
{
    /// <summary>Pesma se ne skida (lokalni fajl) ili izvor ne zna za nju.</summary>
    None,

    /// <summary>Još nije skinuta; skida se kad zatreba.</summary>
    NotDownloaded,

    /// <summary>Skidanje je počelo, ali bajtovi još ne stižu (yt-dlp čita podatke o videu).</summary>
    Connecting,

    /// <summary>Skida se; napredak je u <see cref="MediaDownloadState.Progress"/>.</summary>
    Downloading,

    /// <summary>Skinuta je i pušta se odmah.</summary>
    Downloaded,
}
