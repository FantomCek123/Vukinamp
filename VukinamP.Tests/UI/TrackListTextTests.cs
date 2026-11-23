using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

public sealed class TrackListTextTests
{
    private static Track Song(string name = "pesma") => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    [Fact]
    public void GetName_ArtistAndTitle_AreJoined() =>
        Assert.Equal("Đorđe - Ćaletova pesma", TrackRowText.GetName(Song() with { Artist = "Đorđe", Title = "Ćaletova pesma" }));

    [Fact]
    public void GetName_TitleOnly_IsTitle() => Assert.Equal("Naslov", TrackRowText.GetName(Song() with { Title = "Naslov" }));

    [Fact]
    public void GetName_ArtistOnly_FallsBackToDisplayTitle() =>
        Assert.Equal("pesma", TrackRowText.GetName(Song() with { Artist = "Neko" }));

    [Fact]
    public void GetName_NoMetadata_IsFileName() => Assert.Equal("pesma", TrackRowText.GetName(Song()));

    [Fact]
    public void GetLabel_NumbersFromOne() => Assert.Equal("1. pesma", TrackRowText.GetLabel(0, Song()));

    [Fact]
    public void GetDuration_KnownAndUnknown()
    {
        Assert.Equal("3:45", TrackRowText.GetDuration(Song() with { Duration = TimeSpan.FromSeconds(225) }));
        Assert.Equal("1:02:03", TrackRowText.GetDuration(Song() with { Duration = TimeSpan.FromSeconds(3723) }));
        Assert.Equal(string.Empty, TrackRowText.GetDuration(Song()));
    }

    [Fact]
    public void AppendQueuePosition_AddsNumberInBrackets() => Assert.Equal("3. pesma [1]", TrackRowText.AppendQueuePosition("3. pesma", 1));

    [Fact]
    public void Progress_NothingPlaying_IsZeroOfTotal()
    {
        Track[] tracks = [Song("a") with { Duration = TimeSpan.FromMinutes(30) }, Song("b") with { Duration = TimeSpan.FromMinutes(30) }];

        Assert.Equal("00:00:00/01:00:00", PlaylistSummary.FormatProgress(tracks, -1, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Progress_SecondTrack_AddsEarlierTracksAndPosition()
    {
        Track[] tracks =
        [
            Song("a") with { Duration = TimeSpan.FromSeconds(200) },
            Song("b") with { Duration = TimeSpan.FromSeconds(300) },
            Song("c") with { Duration = TimeSpan.FromSeconds(100) },
        ];

        Assert.Equal("00:03:35/00:10:00", PlaylistSummary.FormatProgress(tracks, 1, TimeSpan.FromSeconds(15.9)));
    }

    [Fact]
    public void Progress_PositionPastDuration_IsClamped_AndUnknownDurationCountsZero()
    {
        Track[] tracks = [Song("a") with { Duration = TimeSpan.FromSeconds(60) }, Song("b")];

        Assert.Equal("00:01:00/00:01:00", PlaylistSummary.FormatProgress(tracks, 0, TimeSpan.FromSeconds(90)));
        Assert.Equal("00:01:30/00:01:00", PlaylistSummary.FormatProgress(tracks, 1, TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void FormatClock_AlwaysHoursMinutesSeconds()
    {
        Assert.Equal("00:00:00", PlaylistSummary.FormatClock(TimeSpan.Zero));
        Assert.Equal("00:00:00", PlaylistSummary.FormatClock(TimeSpan.FromSeconds(-3)));
        Assert.Equal("01:02:03", PlaylistSummary.FormatClock(new TimeSpan(1, 2, 3)));
        Assert.Equal("123:00:59", PlaylistSummary.FormatClock(TimeSpan.FromHours(123) + TimeSpan.FromSeconds(59.99)));
    }

    [Fact]
    public void DownloadState_MarksRowWhileDownloading()
    {
        Assert.Equal("1. A [\u2193 45%]", TrackRowText.AppendDownloadState("1. A", new MediaDownloadState(MediaDownloadPhase.Downloading, 0.459)));
        Assert.Equal("1. A [\u2193 \u2026]", TrackRowText.AppendDownloadState("1. A", new MediaDownloadState(MediaDownloadPhase.Connecting)));
        Assert.Equal("1. A", TrackRowText.AppendDownloadState("1. A", new MediaDownloadState(MediaDownloadPhase.Downloaded)));
        Assert.Equal("1. A", TrackRowText.AppendDownloadState("1. A", new MediaDownloadState(MediaDownloadPhase.NotDownloaded)));
        Assert.Equal("1. A", TrackRowText.AppendDownloadState("1. A", MediaDownloadState.None));
    }

    [Fact]
    public void DownloadState_OnlyNotDownloadedIsDimmed()
    {
        Assert.True(TrackRowText.IsDimmed(new MediaDownloadState(MediaDownloadPhase.NotDownloaded)));
        Assert.False(TrackRowText.IsDimmed(new MediaDownloadState(MediaDownloadPhase.Downloaded)));
        Assert.False(TrackRowText.IsDimmed(new MediaDownloadState(MediaDownloadPhase.Downloading, 0.1)));
        Assert.False(TrackRowText.IsDimmed(MediaDownloadState.None));
    }

    [Fact]
    public void LoadingTitle_ShowsDownloadProgress()
    {
        Assert.Equal("Downloading 45%: A", TrackRowText.GetLoadingTitle("A", new MediaDownloadState(MediaDownloadPhase.Downloading, 0.45)));
        Assert.Equal("Connecting to YouTube\u2026 A", TrackRowText.GetLoadingTitle("A", new MediaDownloadState(MediaDownloadPhase.Connecting)));
        Assert.Null(TrackRowText.GetLoadingTitle("A", new MediaDownloadState(MediaDownloadPhase.Downloaded)));
        Assert.Null(TrackRowText.GetLoadingTitle("A", MediaDownloadState.None));
    }
}
