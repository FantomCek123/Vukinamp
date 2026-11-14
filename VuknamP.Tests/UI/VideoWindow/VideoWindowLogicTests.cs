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

    [Fact]
    public void WindowLayout_PictureBetweenBars_ButtonsInBottomBar()
    {
        var areas = VideoWindowLayout.Compute(new Size(300, 200));

        Assert.Equal(new Rectangle(0, 0, 300, VideoWindowLayout.TitleBarHeight), areas.TitleBar);
        Assert.Equal(new Rectangle(0, VideoWindowLayout.TitleBarHeight, 300, 200 - VideoWindowLayout.ChromeHeight), areas.Video);
        Assert.Equal(200, areas.BottomBar.Bottom);
        Rectangle[] buttons = [areas.FullscreenButton, areas.NormalSizeButton, areas.DoubleSizeButton, areas.MenuButton];
        Assert.All(buttons, button => Assert.True(areas.BottomBar.Contains(button)));
        for (var index = 1; index < buttons.Length; index++)
        {
            Assert.True(buttons[index - 1].Right < buttons[index].Left);
        }

        Assert.True(areas.Info.Left > areas.MenuButton.Right);
        Assert.True(areas.TitleBar.Contains(areas.CloseButton));
    }

    [Fact]
    public void WindowLayout_HitTest()
    {
        var areas = VideoWindowLayout.Compute(new Size(300, 200));

        Assert.Equal(VideoWindowPart.CloseButton, VideoWindowLayout.HitTest(areas, Center(areas.CloseButton)));
        Assert.Equal(VideoWindowPart.MinimizeButton, VideoWindowLayout.HitTest(areas, Center(areas.MinimizeButton)));
        Assert.True(areas.MinimizeButton.Right < areas.CloseButton.Left);
        Assert.Equal(VideoWindowPart.TitleBar, VideoWindowLayout.HitTest(areas, new Point(50, 5)));
        Assert.Equal(VideoWindowPart.Video, VideoWindowLayout.HitTest(areas, new Point(150, 100)));
        Assert.Equal(VideoWindowPart.FullscreenButton, VideoWindowLayout.HitTest(areas, Center(areas.FullscreenButton)));
        Assert.Equal(VideoWindowPart.NormalSizeButton, VideoWindowLayout.HitTest(areas, Center(areas.NormalSizeButton)));
        Assert.Equal(VideoWindowPart.DoubleSizeButton, VideoWindowLayout.HitTest(areas, Center(areas.DoubleSizeButton)));
        Assert.Equal(VideoWindowPart.MenuButton, VideoWindowLayout.HitTest(areas, Center(areas.MenuButton)));
    }

    [Fact]
    public void WindowLayout_SmallerThanMinimum_UsesMinimum()
    {
        var areas = VideoWindowLayout.Compute(new Size(10, 10));

        Assert.Equal(VideoWindowLayout.MinimumSize.Width, areas.TitleBar.Width);
        Assert.True(areas.Video.Height > 0);
    }

    [Fact]
    public void ControlBarLayout_PartsInsideBar_WithoutOverlap()
    {
        var areas = VideoControlBarLayout.Compute(960);
        Rectangle[] parts =
        [
            areas.PositionBar, areas.Previous, areas.PlayPause, areas.Stop, areas.Next, areas.Time, areas.Title, areas.Volume, areas.WindowButton,
        ];

        Assert.Equal(new Rectangle(0, 0, 960, VideoControlBarLayout.Height), areas.Bar);
        Assert.All(parts, part => Assert.True(areas.Bar.Contains(part), part.ToString()));
        for (var first = 0; first < parts.Length; first++)
        {
            for (var second = first + 1; second < parts.Length; second++)
            {
                Assert.False(parts[first].IntersectsWith(parts[second]), $"{parts[first]} i {parts[second]}");
            }
        }

        Assert.True(areas.Title.Width > 400);
        Assert.Equal(VideoControlBarLayout.MinimumWidth, VideoControlBarLayout.Compute(100).Bar.Width);
    }

    [Fact]
    public void ControlBarLayout_HitTest()
    {
        var areas = VideoControlBarLayout.Compute(960);

        Assert.Equal(VideoControlPart.PositionBar, VideoControlBarLayout.HitTest(areas, Center(areas.PositionBar)));
        Assert.Equal(VideoControlPart.Previous, VideoControlBarLayout.HitTest(areas, Center(areas.Previous)));
        Assert.Equal(VideoControlPart.PlayPause, VideoControlBarLayout.HitTest(areas, Center(areas.PlayPause)));
        Assert.Equal(VideoControlPart.Stop, VideoControlBarLayout.HitTest(areas, Center(areas.Stop)));
        Assert.Equal(VideoControlPart.Next, VideoControlBarLayout.HitTest(areas, Center(areas.Next)));
        Assert.Equal(VideoControlPart.Volume, VideoControlBarLayout.HitTest(areas, Center(areas.Volume)));
        Assert.Equal(VideoControlPart.WindowButton, VideoControlBarLayout.HitTest(areas, Center(areas.WindowButton)));
        Assert.Equal(VideoControlPart.Bar, VideoControlBarLayout.HitTest(areas, Center(areas.Title)));
        Assert.Equal(VideoControlPart.None, VideoControlBarLayout.HitTest(areas, new Point(10, -5)));
    }

    [Fact]
    public void ControlBarVisibility_ShowsOnMove_HidesAfterThreeSeconds()
    {
        var visibility = new ControlBarVisibility();
        Assert.False(visibility.IsShown(TimeSpan.Zero, isHeld: false));

        visibility.NoteMouseMoved(TimeSpan.FromSeconds(10));
        Assert.True(visibility.IsShown(TimeSpan.FromSeconds(12.9), isHeld: false));
        Assert.False(visibility.IsShown(TimeSpan.FromSeconds(13), isHeld: false));
        Assert.False(visibility.IsShown(TimeSpan.FromSeconds(13.5), isHeld: true));
    }

    [Fact]
    public void ControlBarVisibility_StaysWhileHeld_ThenThreeMoreSeconds()
    {
        var visibility = new ControlBarVisibility();
        visibility.NoteMouseMoved(TimeSpan.Zero);

        Assert.True(visibility.IsShown(TimeSpan.FromSeconds(20), isHeld: true));
        Assert.True(visibility.IsShown(TimeSpan.FromSeconds(22.5), isHeld: false));
        Assert.False(visibility.IsShown(TimeSpan.FromSeconds(23), isHeld: false));

        visibility.NoteMouseMoved(TimeSpan.FromSeconds(30));
        visibility.Hide();
        Assert.False(visibility.IsShown(TimeSpan.FromSeconds(30), isHeld: false));
    }

    [Fact]
    public void Osd_ShowsUntilExpired_NewTextReplacesOld()
    {
        var osd = new VideoOsd();
        Assert.Null(osd.GetText(TimeSpan.Zero));

        osd.Show("Izvo\u0111a\u010d - Spot", TimeSpan.FromSeconds(1), VideoOsd.TitleDuration);
        Assert.Equal("Izvo\u0111a\u010d - Spot", osd.GetText(TimeSpan.FromSeconds(4.9)));

        osd.Show("Audio delay: +50 ms", TimeSpan.FromSeconds(2), VideoOsd.NoticeDuration);
        Assert.Equal("Audio delay: +50 ms", osd.GetText(TimeSpan.FromSeconds(3.9)));
        Assert.Null(osd.GetText(TimeSpan.FromSeconds(4)));

        osd.Show("x", TimeSpan.Zero, VideoOsd.NoticeDuration);
        osd.Clear();
        Assert.Null(osd.GetText(TimeSpan.Zero));
    }

    [Theory]
    [InlineData(95.0, 5.0, 5.0)]
    [InlineData(98.0, 5.0, 2.0)]
    [InlineData(94.6, 5.0, 5.0)]
    public void Crossfade_AtEndOfTrack_FadesForRemainingTime(double position, double overlap, double expected) =>
        Assert.Equal(
            TimeSpan.FromSeconds(expected),
            VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(position), TimeSpan.FromSeconds(100), TimeSpan.FromSeconds(overlap)));

    [Fact]
    public void Crossfade_NotAtEnd_Gapless_OrUnknownDuration_HasNoFade()
    {
        var duration = TimeSpan.FromSeconds(100);

        Assert.Null(VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(30), duration, TimeSpan.FromSeconds(5)));
        Assert.Null(VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(94), duration, TimeSpan.FromSeconds(5)));
        Assert.Null(VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(99), duration, TimeSpan.Zero));
        Assert.Null(VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(99), null, TimeSpan.FromSeconds(5)));
        Assert.Null(VideoCrossfade.GetFadeDuration(TimeSpan.FromSeconds(100), duration, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Crossfade_OpacityFalls_OldTimeAdvances()
    {
        var fade = new VideoCrossfade(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(96));
        Assert.Equal(1, fade.Opacity);

        fade.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0.75, fade.Opacity, 3);
        Assert.Equal(TimeSpan.FromSeconds(97), fade.OldVideoTime);
        Assert.False(fade.IsFinished);

        fade.Advance(TimeSpan.FromSeconds(-1));
        fade.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(0, fade.Opacity);
        Assert.True(fade.IsFinished);
    }

    [Fact]
    public void AspectRatio_ForDrawingAndSizing()
    {
        Assert.Equal(1.5, VideoLayout.GetDisplayAspect(VideoAspectRatio.Auto, 1.5));
        Assert.Equal(16.0 / 9, VideoLayout.GetDisplayAspect(VideoAspectRatio.Wide, 1.5));
        Assert.Equal(4.0 / 3, VideoLayout.GetDisplayAspect(VideoAspectRatio.Standard, 1.5));
        Assert.Equal(0, VideoLayout.GetDisplayAspect(VideoAspectRatio.Stretch, 1.5));
        Assert.Equal(1.5, VideoLayout.GetSizingAspect(VideoAspectRatio.Stretch, 1.5));
    }

    [Fact]
    public void AspectRatio_CyclesThroughAll()
    {
        Assert.Equal(VideoAspectRatio.Wide, VideoLayout.Next(VideoAspectRatio.Auto));
        Assert.Equal(VideoAspectRatio.Standard, VideoLayout.Next(VideoAspectRatio.Wide));
        Assert.Equal(VideoAspectRatio.Stretch, VideoLayout.Next(VideoAspectRatio.Standard));
        Assert.Equal(VideoAspectRatio.Auto, VideoLayout.Next(VideoAspectRatio.Stretch));
    }

    [Fact]
    public void VideoSize_ForNormalHalfAndDouble()
    {
        var frame = new Size(1280, 720);

        Assert.Equal(new Size(1280, 720), VideoLayout.GetVideoSize(frame, 16.0 / 9, 1));
        Assert.Equal(new Size(640, 360), VideoLayout.GetVideoSize(frame, 16.0 / 9, 0.5));
        Assert.Equal(new Size(2560, 1440), VideoLayout.GetVideoSize(frame, 16.0 / 9, 2));

        // Anamorfni DVD (720\u00d7576, 16:9) i 4:3 preko slike 16:9.
        Assert.Equal(new Size(1024, 576), VideoLayout.GetVideoSize(new Size(720, 576), 16.0 / 9, 1));
        Assert.Equal(new Size(960, 720), VideoLayout.GetVideoSize(frame, 4.0 / 3, 1));
        Assert.Equal(Size.Empty, VideoLayout.GetVideoSize(Size.Empty, 1, 1));
    }

    [Fact]
    public void ClientSize_AddsChrome_AndShrinksToScreenKeepingShape()
    {
        var minimum = new Size(120, 68);

        Assert.Equal(new Size(640, 388), VideoLayout.GetClientSize(new Size(640, 360), 28, new Size(1920, 1040), minimum));

        // 2560\u00d71440 na ekranu 1920\u00d71040: visina slike najvi\u0161e 1012, \u0161irina po odnosu stranica.
        Assert.Equal(new Size(1799, 1040), VideoLayout.GetClientSize(new Size(2560, 1440), 28, new Size(1920, 1040), minimum));
        Assert.Equal(minimum, VideoLayout.GetClientSize(new Size(4, 2), 28, new Size(1920, 1040), minimum));
    }

    [Fact]
    public void KeepInside_MovesWindowOntoScreen()
    {
        var area = new Rectangle(0, 0, 1920, 1040);

        Assert.Equal(new Point(100, 100), VideoLayout.KeepInside(new Rectangle(100, 100, 640, 400), area));
        Assert.Equal(new Point(1280, 640), VideoLayout.KeepInside(new Rectangle(1500, 900, 640, 400), area));
        Assert.Equal(new Point(0, 0), VideoLayout.KeepInside(new Rectangle(-50, -10, 3000, 2000), area));
    }

    [Fact]
    public void SnapshotFileName_HasTimeAndCleanTrackName()
    {
        var time = new DateTime(2026, 11, 14, 21, 5, 33, DateTimeKind.Local);

        Assert.Equal("VuknamP 2026-11-14 21-05-33 Izvo\u0111a\u010d - Spot.png", SnapshotFileName.Create("Izvo\u0111a\u010d - Spot", time));
        Assert.Equal("VuknamP 2026-11-14 21-05-33 AC_DC - What_ Live.png", SnapshotFileName.Create("AC/DC - What? Live...", time));
        Assert.Equal("VuknamP 2026-11-14 21-05-33.png", SnapshotFileName.Create("  ", time));
        Assert.True(SnapshotFileName.Create(new string('a', 500), time).Length < 120);
    }

    [Fact]
    public void SnapshotFileName_FreePath_AddsNumber()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\Slike\a.png", @"C:\Slike\a (2).png" };

        Assert.Equal(@"C:\Slike\a (3).png", SnapshotFileName.GetFreePath(@"C:\Slike", "a.png", taken.Contains));
        Assert.Equal(@"C:\Slike\b.png", SnapshotFileName.GetFreePath(@"C:\Slike", "b.png", taken.Contains));
    }

    [Fact]
    public void VideoText_InfoAndNotices()
    {
        Assert.Equal("H.264, 1920\u00d71080, 23.98 fps", VideoText.FormatInfo(new VuknamP.Video.Decoding.VideoStreamInfo(1920, 1080, 23.976, 1, TimeSpan.Zero, "H.264", true)));
        Assert.Equal("HEVC, 640\u00d7360", VideoText.FormatInfo(new VuknamP.Video.Decoding.VideoStreamInfo(640, 360, 0, 1, TimeSpan.Zero, "HEVC", false)));
        Assert.Equal("Aspect ratio: 4:3", VideoText.FormatAspectRatio(VideoAspectRatio.Standard));
        Assert.Equal("Snapshot saved: a.png", VideoText.FormatSnapshotSaved(@"C:\Slike\a.png"));
    }

    private static Point Center(Rectangle bounds) => new(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
}
