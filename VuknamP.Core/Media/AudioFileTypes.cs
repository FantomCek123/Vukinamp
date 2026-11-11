using System.Collections.Frozen;

namespace VuknamP.Core.Media;

/// <summary>
/// Tipovi lokalnih audio fajlova koje plejer pušta (dekoderi Media Foundation-a).
/// Jedno mesto za dijalog za otvaranje, uvoz foldera, prevlačenje i povezivanje tipova fajlova.
/// </summary>
public static class AudioFileTypes
{
    private static readonly string[] SupportedExtensions = [".mp3", ".m4a", ".aac", ".mp4", ".wav", ".flac"];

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
