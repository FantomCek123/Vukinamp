using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Tests.Core;

public sealed class TrackTests
{
    private static readonly LocalFileLocation SongLocation = LocalFileLocation.FromPath(@"C:\Music\Song.mp3");

    [Fact]
    public void Id_ComesFromLocation()
    {
        var track = new Track(SongLocation);

        Assert.Equal(SongLocation.Id, track.Id);
    }

    [Fact]
    public void NewTrack_HasEmptyMetadata()
    {
        var track = new Track(SongLocation);

        Assert.Equal(string.Empty, track.Title);
        Assert.Equal(string.Empty, track.Artist);
        Assert.Null(track.Duration);
    }

    [Fact]
    public void DisplayTitle_WithoutTitle_UsesLocationName()
    {
        Assert.Equal("Song", new Track(SongLocation).DisplayTitle);
    }

    [Fact]
    public void DisplayTitle_WithTitle_UsesTitle()
    {
        var track = new Track(SongLocation) { Title = "Pesma" };

        Assert.Equal("Pesma", track.DisplayTitle);
    }

    [Fact]
    public void With_KeepsIdentity()
    {
        var track = new Track(SongLocation) { Title = "Stari" };
        var renamed = track with { Title = "Novi", Duration = TimeSpan.FromMinutes(3) };

        Assert.Equal(track.Id, renamed.Id);
        Assert.Equal("Novi", renamed.Title);
    }

    [Fact]
    public void Duration_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Track(SongLocation) { Duration = TimeSpan.FromSeconds(-1) });
    }

    [Fact]
    public void Constructor_NullLocation_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Track(null!));
    }
}
