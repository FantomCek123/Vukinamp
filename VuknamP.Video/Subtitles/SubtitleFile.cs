using System.Text;

namespace VuknamP.Video.Subtitles;

/// <summary>
/// Fajlovi titlova: koje ekstenzije se čitaju, koji fajl pored videa pripada videu i kako se pogađa kodna strana.
/// </summary>
/// <remarks>
/// Titlovi sa interneta su često u staroj kodnoj strani, ne u UTF-8. Redosled: oznaka na početku fajla (BOM), pa
/// ispravan UTF-8, pa Windows-1251 (ćirilica) kad je većina slova iznad ASCII-ja, a inače Windows-1250 (latinica
/// srednje Evrope: čćšđž; zapadna slova äöüé su u njoj na istim mestima kao u 1252).
/// </remarks>
public static class SubtitleFile
{
    public const int CentralEuropeanCodePage = 1250;
    public const int CyrillicCodePage = 1251;

    // Fajl titlova veći od ovoga nije titl (zaštita od pogrešno izabranog fajla).
    private const long MaxFileBytes = 16L * 1024 * 1024;

    private const byte FirstHighLetter = 0xC0;
    private const byte LastAscii = 0x7F;

    private static readonly string[] SupportedExtensions = [".srt", ".vtt"];

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static SubtitleFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Ekstenzije za dijalog i prevlačenje (sa tačkom).</summary>
    public static IReadOnlyList<string> Extensions => SupportedExtensions;

    /// <summary>Filter za dijalog "Load subtitles…".</summary>
    public static string DialogFilter => "Subtitles (*.srt;*.vtt)|*.srt;*.vtt|All files (*.*)|*.*";

    public static bool IsSubtitleFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var extension = Path.GetExtension(path);
        return SupportedExtensions.Any(supported => string.Equals(supported, extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Titlovi koji pripadaju videu: fajl istog imena u istom folderu (<c>film.srt</c>, <c>film.vtt</c>), pa sa oznakom
    /// jezika (<c>film.sr.srt</c>, <c>film.en.srt</c>, po abecedi); null kad ih nema ili folder ne može da se pročita.
    /// </summary>
    public static string? FindFor(string videoPath)
    {
        ArgumentNullException.ThrowIfNull(videoPath);

        var folder = Path.GetDirectoryName(videoPath);
        var name = Path.GetFileNameWithoutExtension(videoPath);
        if (string.IsNullOrEmpty(folder) || name.Length == 0)
        {
            return null;
        }

        try
        {
            foreach (var extension in SupportedExtensions)
            {
                var exact = Path.Combine(folder, name + extension);
                if (File.Exists(exact))
                {
                    return exact;
                }
            }

            var prefix = name + ".";
            return Directory.EnumerateFiles(folder, prefix + "*")
                .Where(file => IsSubtitleFile(file) && Path.GetFileName(file).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Čita i raščlanjuje fajl titlova (sporo za UI nit: disk); baca <see cref="IOException"/> kad ne može.</summary>
    public static SubtitleTrack Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var info = new FileInfo(path);
        if (info.Length > MaxFileBytes)
        {
            throw new IOException("Fajl je prevelik da bi bio titl: " + path);
        }

        return SubtitleParser.Parse(Decode(File.ReadAllBytes(path)));
    }

    /// <summary>Tekst iz bajtova fajla, uz pogađanje kodne strane (vidi napomenu klase).</summary>
    public static string Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        var bom = DetectBom(bytes, out var bomLength);
        if (bom is not null)
        {
            return bom.GetString(bytes, bomLength, bytes.Length - bomLength);
        }

        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(GuessCodePage(bytes)).GetString(bytes);
        }
    }

    /// <summary>1251 kad je većina slova iznad ASCII-ja (ćirilica), inače 1250.</summary>
    public static int GuessCodePage(ReadOnlySpan<byte> bytes)
    {
        var asciiLetters = 0;
        var highLetters = 0;
        foreach (var value in bytes)
        {
            if (value >= FirstHighLetter)
            {
                highLetters++;
            }
            else if (value <= LastAscii && char.IsAsciiLetter((char)value))
            {
                asciiLetters++;
            }
        }

        return highLetters > asciiLetters ? CyrillicCodePage : CentralEuropeanCodePage;
    }

    private static Encoding? DetectBom(byte[] bytes, out int length)
    {
        if (bytes is [0xEF, 0xBB, 0xBF, ..])
        {
            length = 3;
            return Encoding.UTF8;
        }

        if (bytes is [0xFF, 0xFE, ..])
        {
            length = 2;
            return Encoding.Unicode;
        }

        if (bytes is [0xFE, 0xFF, ..])
        {
            length = 2;
            return Encoding.BigEndianUnicode;
        }

        length = 0;
        return null;
    }
}
