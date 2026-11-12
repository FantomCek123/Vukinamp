using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.UI.PlaylistWindow;

namespace VuknamP.Tests.UI;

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
    public void Summary_NoSelection_ShowsCountAndTotal()
    {
        Track[] tracks = [Song("a") with { Duration = TimeSpan.FromMinutes(3) }, Song("b") with { Duration = TimeSpan.FromMinutes(4) }];

        Assert.Equal("Pesama: 2, 7:00", PlaylistSummary.Format(tracks, []));
    }

    [Fact]
    public void Summary_WithSelection_ShowsSelectedAndTotal()
    {
        Track[] tracks = [Song("a") with { Duration = TimeSpan.FromMinutes(3) }, Song("b") with { Duration = TimeSpan.FromMinutes(4) }];

        Assert.Equal("Izabrano: 1 od 2, 4:00 / 7:00", PlaylistSummary.Format(tracks, [tracks[1]]));
    }

    [Fact]
    public void Summary_UnknownDuration_AddsPlus()
    {
        Track[] tracks = [Song("a") with { Duration = TimeSpan.FromMinutes(3) }, Song("b")];

        Assert.Equal("Pesama: 2, 3:00+", PlaylistSummary.Format(tracks, []));
    }

    [Fact]
    public void Summary_Empty_IsZero() => Assert.Equal("Pesama: 0, 0:00", PlaylistSummary.Format([], []));
}
