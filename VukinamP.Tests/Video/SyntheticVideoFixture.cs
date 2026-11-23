using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Video;

/// <summary>Jedan sintetički video za sve testove klase: 25 slika, 10 u sekundi (2,5 s), i WAV bez slike.</summary>
public sealed class SyntheticVideoFixture : IDisposable
{
    public const int FrameCount = 25;
    public const int FramesPerSecond = 10;

    public static readonly TimeSpan FrameDuration = TimeSpan.FromSeconds(1.0 / FramesPerSecond);

    private readonly TempDirectory _directory = new();

    public SyntheticVideoFixture()
    {
        VideoPath = _directory.Combine("sintetički video #1.mp4");
        SyntheticVideoWriter.Write(VideoPath, FrameCount, FramesPerSecond);

        AudioOnlyPath = _directory.Combine("samo zvuk.wav");
        Audio.AudioTestFiles.WriteWav(AudioOnlyPath);
    }

    public string VideoPath { get; }

    public string AudioOnlyPath { get; }

    public string Combine(string name) => _directory.Combine(name);

    public void Dispose() => _directory.Dispose();
}
