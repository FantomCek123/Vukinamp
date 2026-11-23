using VukinamP.Sources.Processes;
using VukinamP.Sources.YtDlp;

namespace VukinamP.Tests.Sources;

/// <summary>Prepoznavanje vrste greške iz poruka yt-dlp-a (oblici kakve yt-dlp zaista ispisuje).</summary>
public sealed class YtDlpErrorClassifierTests
{
    [Theory]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Video unavailable. This video has been removed by the uploader")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Private video. Sign in if you've been granted access to this video")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: The uploader has not made this video available in your country")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Video unavailable. This video contains content from SME, who has blocked it in your country on copyright grounds")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Sign in to confirm your age. This video may be inappropriate for some users.")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Join this channel to get access to members-only content like this video, and other exclusive perks.")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Video unavailable. This video is no longer available because the YouTube account associated with this video has been terminated.")]
    [InlineData("ERROR: [youtube:tab] PLxxxx: The playlist does not exist.")]
    [InlineData("ERROR: Unsupported URL: https://example.com/watch")]
    [InlineData("ERROR: [youtube:truncated_id] dQw4w: Incomplete YouTube ID dQw4w. URL https://www.youtube.com/watch?v=dQw4w looks truncated.")]
    public void Unavailable(string standardError)
    {
        Assert.Equal(YtDlpErrorKind.Unavailable, YtDlpErrorClassifier.Classify(standardError).Kind);
    }

    [Theory]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Sign in to confirm you’re not a bot. Use --cookies-from-browser or --cookies for the authentication.")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Sign in to confirm you're not a bot. This helps protect our community.")]
    public void BotCheck(string standardError)
    {
        Assert.Equal(YtDlpErrorKind.BotCheck, YtDlpErrorClassifier.Classify(standardError).Kind);
    }

    [Theory]
    [InlineData("ERROR: unable to download video data: HTTP Error 403: Forbidden")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Unable to download webpage: HTTP Error 403: Forbidden (caused by <HTTPError 403: Forbidden>)")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Unable to extract initial player response; please report this issue on  https://github.com/yt-dlp/yt-dlp/issues?q= , filling out the appropriate issue template. Confirm you are on the latest version using  yt-dlp -U")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Requested format is not available. Use --list-formats for a list of available formats")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: nsig extraction failed: Some formats may be missing")]
    public void Outdated(string standardError)
    {
        Assert.Equal(YtDlpErrorKind.Outdated, YtDlpErrorClassifier.Classify(standardError).Kind);
    }

    [Theory]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed> (caused by TransportError('<urlopen error [Errno 11001] getaddrinfo failed>'))")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Unable to download API page: The read operation timed out (caused by TransportError('The read operation timed out'))")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: Video unavailable. This content isn’t available, try again later.")]
    [InlineData("ERROR: unable to download video data: HTTP Error 503: Service Unavailable")]
    [InlineData("ERROR: [youtube] dQw4w9WgXcQ: HTTP Error 429: Too Many Requests")]
    [InlineData("ConnectionResetError: [WinError 10054] An existing connection was forcibly closed by the remote host")]
    public void Transient(string standardError)
    {
        Assert.Equal(YtDlpErrorKind.Transient, YtDlpErrorClassifier.Classify(standardError).Kind);
    }

    [Fact]
    public void WarningsAreIgnored_WhenErrorLineExists()
    {
        var standardError = "WARNING: [youtube] Sign in to confirm you’re not a bot (retrying)\nWARNING: HTTP Error 403\nERROR: [youtube] abc: Unable to download webpage: timed out";

        var error = YtDlpErrorClassifier.Classify(standardError);

        Assert.Equal(YtDlpErrorKind.Transient, error.Kind);
        Assert.Equal("[youtube] abc: Unable to download webpage: timed out", error.Message);
    }

    [Fact]
    public void Unknown_KeepsMessage()
    {
        var error = YtDlpErrorClassifier.Classify("[debug] something\nERROR: something strange happened\n");

        Assert.Equal(YtDlpErrorKind.Unknown, error.Kind);
        Assert.Equal("something strange happened", error.Message);
    }

    [Fact]
    public void WithoutErrorLine_MessageIsLastLine()
    {
        var error = YtDlpErrorClassifier.Classify("Traceback (most recent call last):\n  File \"x\"\nKeyError: 'formats'\n");

        Assert.Equal(YtDlpErrorKind.Unknown, error.Kind);
        Assert.Equal("KeyError: 'formats'", error.Message);
    }

    [Fact]
    public void TimedOutRun_IsTransient()
    {
        var result = new ProcessRunResult(ProcessRunResult.KilledExitCode, string.Empty, "ERROR: Private video", TimedOut: true);

        Assert.Equal(YtDlpErrorKind.Transient, YtDlpErrorClassifier.Classify(result).Kind);
    }

    [Fact]
    public void EmptyOutput_IsUnknown()
    {
        var error = YtDlpErrorClassifier.Classify(string.Empty);

        Assert.Equal(YtDlpErrorKind.Unknown, error.Kind);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }
}
