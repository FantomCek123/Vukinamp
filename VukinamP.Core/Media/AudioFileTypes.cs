using System.Collections.Frozen;

namespace VukinamP.Core.Media;

/// <summary>
/// Tipovi lokalnih fajlova koje plejer pušta (izvori i dekoderi Media Foundation-a ugrađeni u Windows 10 i 11): zvuk,
/// i video fajlovi čiji se zvuk pušta, a slika ide u prozor "Video".
/// Jedno mesto za dijalog za otvaranje, uvoz foldera, prevlačenje i povezivanje tipova fajlova.
/// </summary>
/// <remarks>
/// Kontejner ne garantuje kodek: npr. AVI sa kodekom koga Windows nema ne može da se pusti (pesma se preskače kao
/// neuspela), a slika bez dekodera se ne prikazuje dok zvuk svira.
/// </remarks>
public static class AudioFileTypes
{
    private static readonly string[] SupportedExtensions =
    [
        ".mp3", ".m4a", ".aac", ".mp4", ".wav", ".flac", ".wma",
        ".avi", ".mkv", ".mov", ".m4v", ".wmv", ".3gp",
    ];

    private static readonly FrozenSet<string> ExtensionSet =
        SupportedExtensions.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Podržane ekstenzije, malim slovima i sa tačkom (<c>.mp3</c>).</summary>
    public static IReadOnlyList<string> Extensions { get; } = Array.AsReadOnly(SupportedExtensions);

    /// <summary>Da li fajl ima podržanu ekstenziju (bez obzira na velika i mala slova). Sadržaj se ne proverava.</summary>
    public static bool IsSupported(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return ExtensionSet.Contains(Path.GetExtension(path));
    }
}
