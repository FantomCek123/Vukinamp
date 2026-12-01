using System.Globalization;

namespace VukinamP.Ffmpeg;

/// <summary>
/// Argumenti FFprobe-a i FFmpeg-a. Premotavanje je <c>-ss</c> pre ulaza: FFmpeg skoči na ključnu sliku i tačno
/// odbaci sve do tražene pozicije, pa izlaz kreće baš od nje (vreme izlaza počinje od nule).
/// </summary>
public static class FfmpegArguments
{
    // Zajedničko za oba programa. -nostdin postoji samo u FFmpeg-u (FFprobe ga odbija: "Option not found") i FFprobe ionako
    // ne čita ulaz.
    private static readonly string[] Common = ["-hide_banner", "-v", "error"];
    private static readonly string[] FfmpegCommon = [.. Common, "-nostdin"];

    /// <summary>Opis fajla kao JSON (format i svi zapisi).</summary>
    public static IReadOnlyList<string> Probe(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        return [.. Common, "-print_format", "json", "-show_format", "-show_streams", filePath];
    }

    /// <summary>
    /// Zvučni zapis kao sirov 32-bitni float (little-endian, kanali isprepletani), u zadatoj frekvenciji i broju
    /// kanala, od <paramref name="start"/>.
    /// </summary>
    public static IReadOnlyList<string> DecodeAudio(string filePath, int streamIndex, TimeSpan start, int channels, int sampleRate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentOutOfRangeException.ThrowIfNegative(streamIndex);
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);

        return
        [
            .. FfmpegCommon,
            .. Seek(start),
            "-i", filePath,
            "-map", Map(streamIndex),
            "-vn", "-sn", "-dn",
            "-ac", channels.ToString(CultureInfo.InvariantCulture),
            "-ar", sampleRate.ToString(CultureInfo.InvariantCulture),
            "-c:a", "pcm_f32le",
            "-f", "f32le",
            "pipe:1",
        ];
    }

    /// <summary>
    /// Video zapis kao sirove slike BGRX (32 bita, red po red odozgo), umanjene na zadatu veličinu sa kvadratnim
    /// pikselima i sa stalnim brojem slika u sekundi (slika <c>n</c> počinje u <c>start + n / frameRate</c>).
    /// </summary>
    /// <param name="useHardwareDecoding">Dekodovanje na grafičkoj karti gde drajver to ume (inače FFmpeg sam ide na procesor).</param>
    public static IReadOnlyList<string> DecodeVideo(
        string filePath,
        int streamIndex,
        TimeSpan start,
        int width,
        int height,
        double frameRate,
        bool useHardwareDecoding)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentOutOfRangeException.ThrowIfNegative(streamIndex);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(frameRate, 0);

        string[] hardware = useHardwareDecoding ? ["-hwaccel", "auto"] : [];
        var size = string.Create(CultureInfo.InvariantCulture, $"scale={width}:{height}:flags=bicubic,setsar=1");

        return
        [
            .. FfmpegCommon,
            .. hardware,
            .. Seek(start),
            "-i", filePath,
            "-map", Map(streamIndex),
            "-an", "-sn", "-dn",
            "-vf", size,
            "-fps_mode", "cfr",
            "-r", frameRate.ToString("0.######", CultureInfo.InvariantCulture),
            "-pix_fmt", "bgr0",
            "-f", "rawvideo",
            "pipe:1",
        ];
    }

    private static string Map(int streamIndex) => string.Create(CultureInfo.InvariantCulture, $"0:{streamIndex}");

    private static string[] Seek(TimeSpan start) =>
        start > TimeSpan.Zero ? ["-ss", start.TotalSeconds.ToString("0.######", CultureInfo.InvariantCulture)] : [];
}
