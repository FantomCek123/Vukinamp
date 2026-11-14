using System.Drawing;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.UI.VideoWindow;
using VuknamP.Video.Settings;

namespace VuknamP.Tests.UI.VideoWindow;

public sealed class VideoWindowLogicTests
{
    private const string VideoPath = @"C:\Muzika\Spot.mp4";

    private static readonly Track LocalTrack = new(LocalFileLocation.FromPath(VideoPath));

    [Theory]
    [InlineData(PlayerStatus.Playing)]
    [InlineData(PlayerStatus.Paused)]
    [InlineData(PlayerStatus.Loading)]
    public void LocalTrack_WhilePlayingPausedOrLoading_HasVideoPath(PlayerStatus status) =>
        Assert.Equal(VideoPath, VideoTrackPolicy.GetVideoPath(LocalTrack, status, VideoDisplayMode.Auto));

    [Fact]
    public void Stopped_NoTrack_VideoOff_OrYouTube_HaveNoVideoPath()
    {
        Assert.Null(VideoTrackPolicy.GetVideoPath(LocalTrack, PlayerStatus.Stopped, VideoDisplayMode.Auto));
        Assert.Null(VideoTrackPolicy.GetVideoPath(null, PlayerStatus.Playing, VideoDisplayMode.Auto));
        Assert.Null(VideoTrackPolicy.GetVideoPath(LocalTrack, PlayerStatus.Playing, VideoDisplayMode.Never));

        Assert.True(YouTubeLocation.TryParse("https://www.youtube.com/watch?v=dQw4w9WgXcQ", out var youTube));
        Assert.Null(VideoTrackPolicy.GetVideoPath(new Track(youTube!), PlayerStatus.Playing, VideoDisplayMode.Auto));
    }

    [Fact]
    public void IsSamePath_IgnoresCase()
    {
        Assert.True(VideoTrackPolicy.IsSamePath(@"C:\A\b.mp4", @"c:\a\B.MP4"));
        Assert.True(VideoTrackPolicy.IsSamePath(null, null));
        Assert.False(VideoTrackPolicy.IsSamePath(@"C:\A\b.mp4", null));
    }

    [Fact]
    public void Fit_WidePicture_GetsBarsAboveAndBelow()
    {
        var target = VideoLayout.Fit(new Rectangle(0, 0, 400, 400), 16.0 / 9);

        Assert.Equal(new Rectangle(0, 87, 400, 225), target);
    }

    [Fact]
    public void Fit_TallPicture_GetsBarsLeftAndRight()
    {
        var target = VideoLayout.Fit(new Rectangle(10, 20, 800, 300), 4.0 / 3);

        Assert.Equal(new Rectangle(210, 20, 400, 300), target);
    }

    [Fact]
    public void Fit_InvalidAspect_FillsArea()
    {
        var area = new Rectangle(0, 0, 320, 200);

        Assert.Equal(area, VideoLayout.Fit(area, 0));
        Assert.Equal(area, VideoLayout.Fit(area, double.NaN));
    }

    [Fact]
    public void PlaceNextTo_RightOfOwner_OrLeftWhenNoRoom()
    {
        var workingArea = new Rectangle(0, 0, 1920, 1040);
        var size = new Size(500, 300);

        Assert.Equal(new Point(650, 100), VideoLayout.PlaceNextTo(new Rectangle(100, 100, 550, 232), size, workingArea));
        Assert.Equal(new Point(800, 100), VideoLayout.PlaceNextTo(new Rectangle(1300, 100, 550, 232), size, workingArea));
        Assert.Equal(new Point(1420, 740), VideoLayout.PlaceNextTo(new Rectangle(1400, 900, 550, 232), size, new Rectangle(1300, 0, 620, 1040)));
    }

    [Theory]
    [InlineData(0, "Audio delay: 0 ms")]
    [InlineData(50, "Audio delay: +50 ms")]
    [InlineData(-1200, "Audio delay: \u22121200 ms")]
    public void AudioDelayText_ShowsSign(int milliseconds, string expected) =>
        Assert.Equal(expected, AudioDelayText.Format(milliseconds));
}
