namespace VukinamP.Sources.Tools;

/// <summary>
/// Alati koje program preuzima sam kad zatrebaju. yt-dlp (pri prvoj YouTube pesmi) od novembra 2025. za YouTube traži
/// JavaScript runtime, pa uz njega ide Deno. FFmpeg (pri prvom fajlu koji Windows ne ume da dekoduje, npr. MKV sa E-AC3
/// zvukom) dekoduje zvuk i sliku. Sva tri su x64 izdanja za Windows (na ARM računarima rade kroz emulaciju).
/// Licence: yt-dlp je Unlicense, Deno MIT, FFmpeg LGPL izdanje (FFmpeg-Builds, ranije BtbN; deljene biblioteke); svi se
/// koriste kao nepromenjeni programi.
/// </summary>
public static class ExternalTools
{
    /// <summary>Prva verzija yt-dlp-a koja za YouTube koristi spoljni JavaScript runtime (Deno).</summary>
    public static readonly Version YtDlpMinimumVersion = new(2025, 11, 12);

    /// <summary>yt-dlp podržava Deno od verzije 2.</summary>
    public static readonly Version DenoMinimumVersion = new(2, 0, 0);

    /// <summary>Folder FFmpeg-a u folderu alata (program, FFprobe i njihovi DLL-ovi).</summary>
    public const string FfmpegDirectory = "ffmpeg";

    /// <summary>FFprobe, pored <c>ffmpeg.exe</c> u <see cref="FfmpegDirectory"/>.</summary>
    public const string FfprobeFileName = "ffprobe.exe";

    public static ExternalToolDefinition YtDlp { get; } = new(
        name: "yt-dlp",
        fileName: "yt-dlp.exe",
        downloadUri: new Uri("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe"),
        checksumUri: new Uri("https://github.com/yt-dlp/yt-dlp/releases/latest/download/SHA2-256SUMS"),
        assetName: "yt-dlp.exe",
        minimumVersion: YtDlpMinimumVersion,
        versionArguments: ["--version"]);

    public static ExternalToolDefinition Deno { get; } = new(
        name: "Deno",
        fileName: "deno.exe",
        downloadUri: new Uri("https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip"),
        checksumUri: new Uri("https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip.sha256sum"),
        assetName: "deno-x86_64-pc-windows-msvc.zip",
        minimumVersion: DenoMinimumVersion,
        versionArguments: ["--version"],
        archiveEntryName: "deno.exe");

    /// <summary>
    /// FFmpeg: poslednje izdanje (master, ime arhive se ne menja), LGPL, deljene biblioteke (~80 MB arhiva). Raspakuje
    /// se ceo folder <c>bin</c> bez FFplay-a (ffmpeg.exe, ffprobe.exe i DLL-ovi). Izdanje nema običan broj verzije
    /// (<c>N-121848-g...</c>), pa je dovoljno da se pokrene.
    /// </summary>
    public static ExternalToolDefinition Ffmpeg { get; } = new(
        name: "FFmpeg",
        fileName: "ffmpeg.exe",
        downloadUri: new Uri("https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl-shared.zip"),
        checksumUri: new Uri("https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/latest/checksums.sha256"),
        assetName: "ffmpeg-master-latest-win64-lgpl-shared.zip",
        minimumVersion: null,
        versionArguments: ["-hide_banner", "-version"],
        archiveDirectoryName: "bin",
        installDirectory: FfmpegDirectory,
        excludedFileNames: ["ffplay.exe"]);
}
