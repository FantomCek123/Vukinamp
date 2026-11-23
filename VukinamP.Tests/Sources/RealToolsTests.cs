using System.Diagnostics;
using VukinamP.Audio.Decoding;
using VukinamP.Core.Media;
using VukinamP.Sources.Processes;
using VukinamP.Sources.Tools;
using VukinamP.Sources.YouTube;
using VukinamP.Sources.YtDlp;
using VukinamP.Tests.Infrastructure;
using Xunit.Abstractions;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Pravo preuzimanje yt-dlp-a i Deno-a sa GitHub-a (oko 65 MB), provera sume, verzije i ažuriranja, pa pravi uvoz i
/// skidanje jednog kratkog javnog YouTube videa (prvi video na YouTube-u, 19 s) i otvaranje skinutog fajla. Radi samo
/// uz promenljivu okruženja <c>VUKINAMP_NETWORK_TESTS=1</c> (ručna provera); inače se odmah završava.
/// </summary>
public sealed class RealToolsTests(ITestOutputHelper testOutput)
{
    private const string EnableVariable = "VUKINAMP_NETWORK_TESTS";
    private const string ShortVideoUrl = "https://www.youtube.com/watch?v=jNQXAC9IVRw";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(20);

    [Fact]
    public async Task DownloadsVerifiesAndRunsRealTools_ThenPlaysYouTubeVideoFromCache()
    {
        if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
        {
            return;
        }

        using var directory = new TempDirectory();
        using var downloader = new HttpFileDownloader();
        var runner = new ProcessRunner();
        using var manager = new ExternalToolManager(directory.Combine("tools"), runner, downloader);
        using var ytDlp = new YtDlpRunner(manager, runner);

        var ytDlpPath = await manager.EnsureInstalledAsync(ExternalTools.YtDlp).WaitAsync(Timeout);
        var denoPath = await manager.EnsureInstalledAsync(ExternalTools.Deno).WaitAsync(Timeout);

        Assert.True(await manager.GetVersionAsync(ExternalTools.YtDlp, ytDlpPath) >= ExternalTools.YtDlpMinimumVersion);
        Assert.True(await manager.GetVersionAsync(ExternalTools.Deno, denoPath) >= ExternalTools.DenoMinimumVersion);

        var output = await ytDlp.RunAsync(["--version"], TimeSpan.FromMinutes(1)).WaitAsync(Timeout);
        Assert.NotNull(ToolVersionParser.Parse(output));
        Assert.True(await ytDlp.UpdateAsync(forced: false).WaitAsync(Timeout));

        var cache = new YouTubeAudioCache(directory.Combine("cache"));
        var importer = new YouTubeTrackImporter(ytDlp, () => YouTubePlaylistLinkMode.WholePlaylist, cache);
        var importClock = Stopwatch.StartNew();
        var imported = await importer.ImportAsync(ShortVideoUrl).WaitAsync(Timeout);
        testOutput.WriteLine($"Uvoz: {importClock.Elapsed.TotalSeconds:F1} s");
        Assert.Empty(imported.Issues);
        var track = Assert.Single(imported.Tracks);
        Assert.False(string.IsNullOrWhiteSpace(track.Title));
        Assert.NotNull(track.Duration);
        Assert.True(cache.HasFreshInfo(((YouTubeLocation)track.Location).VideoId));

        using var resolver = new YouTubeMediaResolver(ytDlp, cache, () => long.MaxValue);
        var downloadClock = Stopwatch.StartNew();
        var resolve = resolver.ResolveAsync(track.Location);
        var sawProgress = false;
        while (!resolve.IsCompleted)
        {
            sawProgress |= resolver.GetState(track.Location).Phase == MediaDownloadPhase.Downloading;
            await Task.Delay(10);
        }

        var media = await resolve.WaitAsync(Timeout);
        testOutput.WriteLine($"Skidanje iz sačuvanih podataka: {downloadClock.Elapsed.TotalSeconds:F1} s, napredak viđen: {sawProgress}");

        Assert.True(new FileInfo(media.FilePath).Length > 0);
        Assert.Equal(MediaDownloadPhase.Downloaded, resolver.GetState(track.Location).Phase);
        Assert.False(File.Exists(cache.GetInfoPath(((YouTubeLocation)track.Location).VideoId)));
        using var stream = AudioFileOpener.Open(media.FilePath);
        Assert.True(stream.TotalTime > TimeSpan.FromSeconds(10));
    }
}
