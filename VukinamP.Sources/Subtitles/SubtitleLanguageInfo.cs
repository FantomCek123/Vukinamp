namespace VukinamP.Sources.Subtitles;

/// <summary>Jezik titlova: ime za prikaz, kod servisa (OpenSubtitles i BSPlayer koriste iste) i oznaka za ime fajla.</summary>
/// <param name="ServiceCodes">Kodovi jezika kod servisa; prvi je glavni (OpenSubtitles traži jedan po upitu).</param>
/// <param name="FileSuffix">Oznaka u imenu skinutog fajla (<c>film.sr.srt</c>).</param>
public sealed record SubtitleLanguageInfo(SubtitleLanguage Language, string Name, IReadOnlyList<string> ServiceCodes, string FileSuffix)
{
    public string ServiceCode => ServiceCodes[0];
}
