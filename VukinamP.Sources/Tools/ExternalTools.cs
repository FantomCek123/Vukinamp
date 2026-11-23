namespace VukinamP.Sources.Tools;

/// <summary>
/// Alati koje program preuzima sam pri prvoj YouTube pesmi. yt-dlp od novembra 2025. za YouTube traži JavaScript
/// runtime, pa uz njega ide Deno. Oba su x64 izdanja za Windows (na ARM računarima rade kroz emulaciju).
/// Licence: yt-dlp je Unlicense, Deno MIT; oba se koriste kao nepromenjeni programi.
/// </summary>
public static class ExternalTools
{
    /// <summary>Prva verzija yt-dlp-a koja za YouTube koristi spoljni JavaScript runtime (Deno).</summary>
    public static readonly Version YtDlpMinimumVersion = new(2025, 11, 12);

    /// <summary>yt-dlp podržava Deno od verzije 2.</summary>
    public static readonly Version DenoMinimumVersion = new(2, 0, 0);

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
}
