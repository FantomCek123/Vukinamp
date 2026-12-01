namespace VukinamP.Ffmpeg;

/// <summary>Putanje programa FFmpeg (dekodovanje) i FFprobe (opis fajla), spremnih za pokretanje.</summary>
/// <param name="FfmpegPath">Puna putanja <c>ffmpeg.exe</c>.</param>
/// <param name="FfprobePath">Puna putanja <c>ffprobe.exe</c>.</param>
public sealed record FfmpegTools(string FfmpegPath, string FfprobePath);
