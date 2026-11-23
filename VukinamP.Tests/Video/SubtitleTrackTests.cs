using VukinamP.Video.Subtitles;

namespace VukinamP.Tests.Video;

public sealed class SubtitleTrackTests
{
    private static readonly SubtitleTrack Track = new(
    [
        Cue(5, 7, "Treći"),
        Cue(1, 3, "Prvi"),
        Cue(3, 4, "Drugi"),
        Cue(6, 9, "Preko trećeg"),
    ]);

    [Theory]
    [InlineData(0.5, null)]
    [InlineData(1, "Prvi")]
    [InlineData(2.9, "Prvi")]
    [InlineData(3, "Drugi")]
    [InlineData(4.5, null)]
    [InlineData(5.5, "Treći")]
    [InlineData(6.5, "Treći\nPreko trećeg")]
    [InlineData(8, "Preko trećeg")]
    [InlineData(9, null)]
    public void GetText_AtTime(double seconds, string? expected) =>
        Assert.Equal(expected, Track.GetText(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void EmptyAndZeroLengthCues_AreDropped()
    {
        var track = new SubtitleTrack([Cue(1, 1, "Nula"), Cue(2, 3, string.Empty), Cue(3, 4, "Ostaje")]);

        Assert.Equal("Ostaje", Assert.Single(track.Cues).Text);
        Assert.Null(SubtitleTrack.Empty.GetText(TimeSpan.FromSeconds(1)));
    }

    private static SubtitleCue Cue(double start, double end, string text) =>
        new(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), text);
}
