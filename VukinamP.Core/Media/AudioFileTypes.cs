using System.Collections.Frozen;

namespace VukinamP.Core.Media;

/// <summary>
/// Tipovi lokalnih fajlova koje plejer pušta: zvuk, i video fajlovi čiji se zvuk pušta, a slika ide u prozor "Video".
/// Jedno mesto za dijalog za otvaranje, uvoz foldera, prevlačenje, pretragu i povezivanje tipova fajlova.
/// </summary>
/// <remarks>
/// Prvo se pokušava Media Foundation (dekoderi ugrađeni u Windows 10 i 11: MP3, AAC, FLAC, WAV, WMA, H.264...), a kad
/// on ne zna format ili kodek (npr. MKV sa E-AC3, AC3 ili DTS zvukom, Opus, Ogg, APE, WebM sa VP9), FFmpeg, koji se
/// preuzme sam pri prvom takvom fajlu. Kontejner i dalje ne garantuje da se fajl može pustiti (oštećen fajl, kodek koga
/// nema ni FFmpeg): takva pesma se preskače kao neuspela.
/// </remarks>
public static class AudioFileTypes
{
    private static readonly string[] AudioExtensions =
    [
        // Windows (Media Foundation)
        ".mp3", ".m4a", ".aac", ".wav", ".flac", ".wma",

        // FFmpeg (i Media Foundation, gde ih Windows ume)
        ".ogg", ".oga", ".opus", ".spx", ".mka", ".m4b", ".mp2", ".mpa", ".mp1", ".ac3", ".eac3", ".dts", ".thd",
        ".mlp", ".ape", ".wv", ".tta", ".tak", ".mpc", ".aif", ".aiff", ".aifc", ".caf", ".au", ".snd", ".amr",
        ".awb", ".dsf", ".dff", ".w64", ".rf64", ".weba", ".ra",
    ];

    private static readonly string[] VideoExtensions =
    [
        // Windows (Media Foundation)
        ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".asf", ".3gp", ".3g2", ".mkv",

        // FFmpeg (i Media Foundation, gde ih Windows ume)
        ".webm", ".ts", ".m2ts", ".mts", ".m2t", ".tp", ".trp", ".mpg", ".mpeg", ".mpe", ".vob",
        ".flv", ".f4v", ".ogv", ".ogm", ".rm", ".rmvb", ".divx", ".mxf", ".dv", ".nut", ".qt", ".evo",
        ".mk3d", ".amv",
    ];

    private static readonly string[] SupportedExtensions = [.. AudioExtensions, .. VideoExtensions];

    private static readonly FrozenSet<string> ExtensionSet =
        SupportedExtensions.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Podržane ekstenzije, malim slovima i sa tačkom (<c>.mp3</c>): prvo zvuk, pa video.</summary>
    public static IReadOnlyList<string> Extensions { get; } = Array.AsReadOnly(SupportedExtensions);

    /// <summary>Da li fajl ima podržanu ekstenziju (bez obzira na velika i mala slova). Sadržaj se ne proverava.</summary>
    public static bool IsSupported(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return ExtensionSet.Contains(Path.GetExtension(path));
    }
}
