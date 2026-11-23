namespace VukinamP.Sources.YtDlp;

/// <summary>Prepoznata greška: vrsta i poruka yt-dlp-a (prvi red "ERROR:", bez prefiksa), za log.</summary>
public sealed record YtDlpError(YtDlpErrorKind Kind, string Message);
