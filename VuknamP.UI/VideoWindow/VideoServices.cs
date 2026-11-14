using Microsoft.Extensions.Logging;
using VuknamP.Video.Decoding;

namespace VuknamP.UI.VideoWindow;

/// <summary>Ono što prozor "Video" dobija od composition root-a: otvaranje slike iz fajla i log.</summary>
/// <param name="Sources">Otvara video zapis fajla (Media Foundation).</param>
/// <param name="Logging">Za dekoder i greške otvaranja.</param>
public sealed record VideoServices(IVideoSourceFactory Sources, ILoggerFactory Logging);
