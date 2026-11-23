using VukinamP.Core.Media;
using VukinamP.Core.Tracks;

namespace VukinamP.Tests.Core;

public sealed class TrackIdTests
{
    [Fact]
    public void Create_JoinsSchemeAndKey()
    {
        var id = TrackId.Create("yt", "dQw4w9WgXcQ");

        Assert.Equal("yt:dQw4w9WgXcQ", id.Value);
        Assert.Equal("yt", id.Scheme);
        Assert.False(id.IsEmpty);
    }

    [Theory]
    [InlineData("", "key")]
    [InlineData("   ", "key")]
    [InlineData("a:b", "key")]
    [InlineData("yt", "")]
    public void Create_InvalidParts_Throws(string scheme, string key)
    {
        Assert.ThrowsAny<ArgumentException>(() => TrackId.Create(scheme, key));
    }

    [Fact]
    public void Default_IsEmptyWithEmptyValue()
    {
        var id = default(TrackId);

        Assert.True(id.IsEmpty);
        Assert.Equal(string.Empty, id.Value);
        Assert.Equal(string.Empty, id.Scheme);
    }

    [Theory]
    [InlineData("yt:dQw4w9WgXcQ")]
    [InlineData(@"file:c:\music\a b.mp3")]
    public void Parse_RoundTripsValue(string text)
    {
        var id = TrackId.Parse(text);

        Assert.Equal(text, id.Value);
        Assert.Equal(id, TrackId.Parse(id.ToString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("noseparator")]
    [InlineData(":key")]
    [InlineData("  :key")]
    [InlineData("scheme:")]
    public void TryParse_InvalidText_ReturnsFalse(string? text)
    {
        Assert.False(TrackId.TryParse(text, out var id));
        Assert.True(id.IsEmpty);
    }

    [Fact]
    public void Parse_InvalidText_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => TrackId.Parse("noseparator"));
    }

    [Fact]
    public void Equality_IsCaseSensitive()
    {
        Assert.NotEqual(TrackId.Parse("yt:abc"), TrackId.Parse("yt:ABC"));
    }

    [Fact]
    public void LocalAndYouTubeIds_NeverCollide()
    {
        var local = LocalFileLocation.FromPath(@"C:\dQw4w9WgXcQ").Id;
        var youTube = YouTubeLocation.FromVideoId("dQw4w9WgXcQ").Id;

        Assert.NotEqual(local, youTube);
        Assert.Equal(LocalFileLocation.Scheme, local.Scheme);
        Assert.Equal(YouTubeLocation.Scheme, youTube.Scheme);
    }
}
