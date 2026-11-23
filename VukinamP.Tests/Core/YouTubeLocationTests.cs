using VukinamP.Core.Media;

namespace VukinamP.Tests.Core;

public sealed class YouTubeLocationTests
{
    private const string VideoId = "dQw4w9WgXcQ";

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("http://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://WWW.YouTube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("  https://www.youtube.com/watch?v=dQw4w9WgXcQ  ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=42s")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG&index=3")]
    [InlineData("https://www.youtube.com/watch?feature=share&v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abcDEF123&t=10")]
    [InlineData("youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ?start=5")]
    [InlineData("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/v/dQw4w9WgXcQ")]
    public void TryParse_SupportedUrls_ExtractVideoId(string text)
    {
        Assert.True(YouTubeLocation.TryParse(text, out var location));
        Assert.Equal(VideoId, location.VideoId);
        Assert.Equal("yt:" + VideoId, location.Id.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData(@"C:\Music\Song.mp3")]
    [InlineData("dQw4w9WgXcQ")]
    [InlineData("https://vimeo.com/123456789")]
    [InlineData("https://notyoutube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ")]
    [InlineData("ftp://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQX")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXc!")]
    [InlineData("https://www.youtube.com/watch?vv=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/playlist?list=PLx0sYbCqOb8TBPRdmBHs5Iftvv9TPboYG")]
    [InlineData("https://www.youtube.com/@channel")]
    [InlineData("https://www.youtube.com/")]
    [InlineData("https://youtu.be/")]
    [InlineData("https://www.youtube.com/shorts/")]
    public void TryParse_InvalidInput_ReturnsFalse(string? text)
    {
        Assert.False(YouTubeLocation.TryParse(text, out var location));
        Assert.Null(location);
    }

    [Fact]
    public void Id_IsCaseSensitive()
    {
        var lower = YouTubeLocation.FromVideoId("dqw4w9wgxcq").Id;
        var mixed = YouTubeLocation.FromVideoId(VideoId).Id;

        Assert.NotEqual(lower, mixed);
    }

    [Fact]
    public void WatchUrl_IsCanonical()
    {
        Assert.True(YouTubeLocation.TryParse("https://youtu.be/dQw4w9WgXcQ?t=10", out var location));
        Assert.Equal(new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"), location.WatchUrl);
    }

    [Theory]
    [InlineData("dQw4w9WgXcQ", true)]
    [InlineData("a-b_c-d_e-f", true)]
    [InlineData("dQw4w9WgXc", false)]
    [InlineData("dQw4w9WgXcQQ", false)]
    [InlineData("dQw4w9WgXc ", false)]
    [InlineData("dQw4w9WgXcč", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidVideoId_ChecksLengthAndCharacters(string? videoId, bool expected)
    {
        Assert.Equal(expected, YouTubeLocation.IsValidVideoId(videoId));
    }

    [Fact]
    public void FromVideoId_Invalid_Throws()
    {
        Assert.Throws<ArgumentException>(() => YouTubeLocation.FromVideoId("bad"));
    }

    [Fact]
    public void Equality_FollowsVideoId()
    {
        Assert.True(YouTubeLocation.TryParse("https://youtu.be/dQw4w9WgXcQ", out var first));
        Assert.True(YouTubeLocation.TryParse("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=1", out var second));

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void DisplayName_IsVideoId()
    {
        Assert.Equal(VideoId, YouTubeLocation.FromVideoId(VideoId).DisplayName);
    }
}
