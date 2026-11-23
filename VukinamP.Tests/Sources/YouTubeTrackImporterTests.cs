using VukinamP.Core.Importing;
using VukinamP.Sources.Importing;
using VukinamP.Sources.YouTube;
using VukinamP.Sources.YtDlp;

namespace VukinamP.Tests.Sources;

/// <summary>Uvoz YouTube linkova preko lažnog yt-dlp-a: argumenti, podešavanje linka plejliste i greške kao problemi.</summary>
public sealed class YouTubeTrackImporterTests
{
    private const string VideoUrl = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
    private const string PlaylistUrl = "https://www.youtube.com/playlist?list=PL123";
    private const string VideoInPlaylistUrl = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123";
    private const string VideoJson = """{"id":"dQw4w9WgXcQ","title":"Song","duration":200}""";
    private const string PlaylistJson = """{"_type":"playlist","entries":[{"id":"aaaaaaaaaaa","title":"A"},{"id":"bbbbbbbbbbb","title":"B"}]}""";

    private readonly FakeYtDlp _ytDlp = new();
    private YouTubePlaylistLinkMode _mode = YouTubePlaylistLinkMode.WholePlaylist;

    private YouTubeTrackImporter CreateImporter() => new(_ytDlp, () => _mode);

    [Fact]
    public async Task Video_ReadsOneTrack_WithoutPlaylist()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult(VideoJson);

        var result = await CreateImporter().ImportAsync(VideoUrl);

        var track = Assert.Single(result.Tracks);
        Assert.Equal("Song", track.Title);
        Assert.Empty(result.Issues);
        var call = Assert.Single(_ytDlp.Calls);
        Assert.Equal(["-J", "--no-playlist", "--", VideoUrl], call.Arguments);
        Assert.Equal(YouTubeTrackImporter.VideoTimeout, call.Timeout);
    }

    [Fact]
    public async Task Playlist_ReadsEntries_Flat()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult(PlaylistJson);

        var result = await CreateImporter().ImportAsync(PlaylistUrl);

        Assert.Equal(["A", "B"], result.Tracks.Select(track => track.Title));
        var call = Assert.Single(_ytDlp.Calls);
        Assert.Equal(["-J", "--flat-playlist", "--", PlaylistUrl], call.Arguments);
        Assert.Equal(YouTubeTrackImporter.PlaylistTimeout, call.Timeout);
    }

    [Fact]
    public async Task VideoInPlaylist_WholePlaylistByDefault()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult(PlaylistJson);

        var result = await CreateImporter().ImportAsync(VideoInPlaylistUrl);

        Assert.Equal(2, result.Tracks.Count);
        Assert.Equal(["-J", "--flat-playlist", "--", VideoInPlaylistUrl], Assert.Single(_ytDlp.Calls).Arguments);
    }

    [Fact]
    public async Task VideoInPlaylist_VideoOnlySetting_AddsTheVideo()
    {
        _mode = YouTubePlaylistLinkMode.VideoOnly;
        _ytDlp.Handler = (_, _) => Task.FromResult(VideoJson);

        var result = await CreateImporter().ImportAsync(VideoInPlaylistUrl);

        Assert.Single(result.Tracks);
        Assert.Equal(["-J", "--no-playlist", "--", VideoUrl], Assert.Single(_ytDlp.Calls).Arguments);
    }

    [Fact]
    public async Task PlaylistLink_VideoOnlySetting_StillAddsPlaylist()
    {
        _mode = YouTubePlaylistLinkMode.VideoOnly;
        _ytDlp.Handler = (_, _) => Task.FromResult(PlaylistJson);

        var result = await CreateImporter().ImportAsync(PlaylistUrl);

        Assert.Equal(2, result.Tracks.Count);
    }

    [Theory]
    [InlineData(YtDlpErrorKind.Unavailable, TrackImportProblem.NotFound)]
    [InlineData(YtDlpErrorKind.BotCheck, TrackImportProblem.SignInRequired)]
    [InlineData(YtDlpErrorKind.Transient, TrackImportProblem.Unavailable)]
    [InlineData(YtDlpErrorKind.ToolUnavailable, TrackImportProblem.Unavailable)]
    [InlineData(YtDlpErrorKind.Outdated, TrackImportProblem.Unavailable)]
    [InlineData(YtDlpErrorKind.Unknown, TrackImportProblem.Unavailable)]
    public async Task Errors_BecomeIssues(YtDlpErrorKind kind, TrackImportProblem problem)
    {
        _ytDlp.Handler = (_, _) => throw new YtDlpException(kind, "yt-dlp: poruka");

        var result = await CreateImporter().ImportAsync(VideoUrl);

        Assert.Empty(result.Tracks);
        var issue = Assert.Single(result.Issues);
        Assert.Equal(new TrackImportIssue(VideoUrl, problem, "yt-dlp: poruka"), issue);
    }

    [Fact]
    public async Task InvalidOutput_IsUnreadable()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult("ERROR? not json");

        var result = await CreateImporter().ImportAsync(VideoUrl);

        Assert.Equal(TrackImportProblem.Unreadable, Assert.Single(result.Issues).Problem);
    }

    [Fact]
    public async Task Cancelled_Throws()
    {
        _ytDlp.Handler = (_, token) => Task.FromCanceled<string>(token);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateImporter().ImportAsync(VideoUrl, cancellation.Token));
    }

    [Fact]
    public void CanImport_OnlyYouTubeLinks()
    {
        var importer = CreateImporter();

        Assert.True(importer.CanImport(VideoUrl));
        Assert.True(importer.CanImport(PlaylistUrl));
        Assert.False(importer.CanImport(@"C:\Muzika\a.mp3"));
        Assert.False(importer.CanImport("https://example.com/a.mp3"));
    }

    [Fact]
    public async Task Chain_SendsLinksToYouTube_AndPathsToLocal()
    {
        _ytDlp.Handler = (_, _) => Task.FromResult(VideoJson);
        var chain = new TrackImporterChain([LocalPathTrackImporter.Instance, CreateImporter()]);

        var result = await chain.ImportAsync([VideoUrl, @"C:\nepostoji\a.mp3", "https://example.com/a.mp3"]);

        Assert.Single(result.Tracks);
        Assert.Equal(
            [TrackImportProblem.NotFound, TrackImportProblem.Unsupported],
            result.Issues.Select(issue => issue.Problem));
    }

    [Fact]
    public async Task Video_SavesInfoForDownload_PlaylistDoesNot()
    {
        using var directory = new VukinamP.Tests.Infrastructure.TempDirectory();
        var cache = new YouTubeAudioCache(directory.Combine("cache"));
        var importer = new YouTubeTrackImporter(_ytDlp, () => _mode, cache);

        _ytDlp.Handler = (_, _) => Task.FromResult(VideoJson);
        await importer.ImportAsync(VideoUrl);
        Assert.Equal(VideoJson, File.ReadAllText(cache.GetInfoPath("dQw4w9WgXcQ")));
        Assert.True(cache.HasFreshInfo("dQw4w9WgXcQ"));

        _ytDlp.Handler = (_, _) => Task.FromResult(PlaylistJson);
        await importer.ImportAsync(PlaylistUrl);
        Assert.False(File.Exists(cache.GetInfoPath("aaaaaaaaaaa")));
    }
}
