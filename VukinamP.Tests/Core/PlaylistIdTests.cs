using VukinamP.Core.Playlists;

namespace VukinamP.Tests.Core;

public sealed class PlaylistIdTests
{
    private const int UniquenessSampleSize = 1000;

    [Fact]
    public void Parse_RoundTripsToString()
    {
        var id = PlaylistId.New();

        Assert.Equal(id, PlaylistId.Parse(id.ToString()));
    }

    [Fact]
    public void New_GivesUniqueNonEmptyIds()
    {
        var ids = Enumerable.Range(0, UniquenessSampleSize).Select(_ => PlaylistId.New()).ToHashSet();

        Assert.Equal(UniquenessSampleSize, ids.Count);
        Assert.DoesNotContain(ids, id => id.IsEmpty);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void TryParse_InvalidText_ReturnsFalse(string? text)
    {
        Assert.False(PlaylistId.TryParse(text, out var id));
        Assert.True(id.IsEmpty);
    }

    [Fact]
    public void Constructor_EmptyGuid_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PlaylistId(Guid.Empty));
    }

    [Fact]
    public void Parse_InvalidText_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => PlaylistId.Parse("not-a-guid"));
    }
}
