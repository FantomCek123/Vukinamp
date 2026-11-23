using Microsoft.Extensions.Logging;
using VukinamP.Sources.Subtitles;
using VukinamP.Video.Decoding;

namespace VukinamP.UI.VideoWindow;

/// <summary>Ono što prozor "Video" dobija od composition root-a: otvaranje slike iz fajla, log i titlove sa interneta.</summary>
/// <param name="Sources">Otvara video zapis fajla (Media Foundation).</param>
/// <param name="Logging">Za dekoder i greške otvaranja.</param>
/// <param name="OnlineSubtitles">Pretraga titlova i tekstova pesama na internetu; bez nje meni nema te stavke.</param>
/// <param name="SubtitlesFolder">Gde se čuvaju skinuti titlovi kad u folder videa ne može da se piše.</param>
public sealed record VideoServices(
    IVideoSourceFactory Sources,
    ILoggerFactory Logging,
    SubtitleSearchService? OnlineSubtitles = null,
    string? SubtitlesFolder = null);
