using VuknamP.Sources.YouTube;

namespace VuknamP.Tests.Sources;

/// <summary>Čitanje napretka skidanja iz redova koje yt-dlp ispisuje po našem šablonu.</summary>
public sealed class YtDlpProgressTests
{
    [Theory]
    [InlineData("[vuknamp-progress] 500 1000 NA", 0.5)]
    [InlineData("[vuknamp-progress] 250 NA 1000.0", 0.25)]
    [InlineData("[vuknamp-progress] 3449447 3449447 NA", 1.0)]
    [InlineData("[vuknamp-progress] 2000 1000 NA", 1.0)]
    public void Parses(string line, double expected)
    {
        Assert.True(YtDlpProgress.TryParse(line, out var fraction));
        Assert.Equal(expected, fraction, precision: 6);
    }

    [Theory]
    [InlineData("[download] Destination: a.m4a")]
    [InlineData("[vuknamp-progress] 500 NA NA")]
    [InlineData("[vuknamp-progress] NA 1000 NA")]
    [InlineData("[vuknamp-progress] 500 0 NA")]
    [InlineData("[vuknamp-progress]")]
    [InlineData("")]
    public void NotProgress(string line)
    {
        Assert.False(YtDlpProgress.TryParse(line, out _));
    }

    [Fact]
    public void Template_StartsWithDownloadStageAndMarker()
    {
        Assert.StartsWith("download:" + YtDlpProgress.Marker + " ", YtDlpProgress.Template, StringComparison.Ordinal);
    }
}
