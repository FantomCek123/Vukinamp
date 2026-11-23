using VukinamP.Sources.YouTube;

namespace VukinamP.Tests.Sources;

/// <summary>Prepoznavanje YouTube linkova: video, plejlista i video iz plejliste.</summary>
public sealed class YouTubeLinkTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("youtu.be/dQw4w9WgXcQ?si=abc")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ&feature=share")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    public void Video(string text)
    {
        Assert.True(YouTubeLink.TryParse(text, out var link));
        Assert.Equal("dQw4w9WgXcQ", link.Video?.VideoId);
        Assert.Null(link.PlaylistId);
    }

    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG", "PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG")]
    [InlineData("https://music.youtube.com/playlist?list=OLAK5uy_abc-DEF", "OLAK5uy_abc-DEF")]
    public void Playlist(string text, string playlistId)
    {
        Assert.True(YouTubeLink.TryParse(text, out var link));
        Assert.Null(link.Video);
        Assert.Equal(playlistId, link.PlaylistId);
    }

    [Fact]
    public void VideoInPlaylist_HasBoth()
    {
        Assert.True(YouTubeLink.TryParse("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=RDdQw4w9WgXcQ&index=2", out var link));

        Assert.Equal("dQw4w9WgXcQ", link.Video?.VideoId);
        Assert.Equal("RDdQw4w9WgXcQ", link.PlaylistId);
        Assert.Equal(Uri.UriSchemeHttps, link.Url.Scheme);
    }

    [Fact]
    public void WithoutScheme_GetsHttps()
    {
        Assert.True(YouTubeLink.TryParse("www.youtube.com/playlist?list=PL123", out var link));

        Assert.Equal("https://www.youtube.com/playlist?list=PL123", link.Url.AbsoluteUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("C:\\Muzika\\pesma.mp3")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/")]
    [InlineData("https://www.youtube.com/playlist?list=")]
    [InlineData("https://www.youtube.com/playlist?list=a<b>")]
    [InlineData("ftp://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    public void NotYouTubeLink(string text)
    {
        Assert.False(YouTubeLink.TryParse(text, out _));
    }
}
