using VukinamP.Core.Playlists;
using VukinamP.Playback.Picking;

namespace VukinamP.Tests.Playback;

public sealed class PlaylistCreditsTests
{
    [Fact]
    public void MissingPlaylist_HasNoCredit()
    {
        Assert.Equal(PlaylistCredits.NoCredit, PlaylistCredits.Empty.GetCredit(PlaylistId.New()));
    }

    [Fact]
    public void StoresNegativeAndPositiveCredits()
    {
        var a = PlaylistId.New();
        var b = PlaylistId.New();

        var credits = new PlaylistCredits([new(a, -0.4), new(b, 0.4)]);

        Assert.Equal(2, credits.Count);
        Assert.Equal(-0.4, credits.GetCredit(a));
        Assert.Equal(0.4, credits.GetCredit(b));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteCredit_Throws(double credit)
    {
        Assert.Throws<ArgumentException>(() => new PlaylistCredits([new(PlaylistId.New(), credit)]));
    }

    [Fact]
    public void EmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistCredits([new(default, 0.1)]));
    }

    [Fact]
    public void DuplicateId_Throws()
    {
        var id = PlaylistId.New();

        Assert.Throws<ArgumentException>(() => new PlaylistCredits([new(id, 0.1), new(id, 0.2)]));
    }
}
