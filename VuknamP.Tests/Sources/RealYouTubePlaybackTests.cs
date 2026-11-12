using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using VuknamP.Audio.Engine;
using VuknamP.Core.Media;
using VuknamP.Core.Playlists;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Sources.Processes;
using VuknamP.Sources.Resolving;
using VuknamP.Sources.Tools;
using VuknamP.Sources.YouTube;
using VuknamP.Sources.YtDlp;
using VuknamP.Tests.Audio;
using VuknamP.Tests.Infrastructure;
using VuknamP.Tests.Settings;
using Xunit.Abstractions;

namespace VuknamP.Tests.Sources;

/// <summary>
/// YouTube pesma kroz ceo lanac kao u programu (pravi yt-dlp, keš, resolver, kontroler i audio engine, lažni izlaz):
/// pesma van plejlisti puštena kad ništa ne svira. Radi samo uz <c>VUKNAMP_NETWORK_TESTS=1</c>.
/// </summary>
public sealed class RealYouTubePlaybackTests(ITestOutputHelper testOutput)
{
    private const string EnableVariable = "VUKNAMP_NETWORK_TESTS";
    private const string ShortVideoUrl = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    [Fact]
    public async Task YouTubeTrackOutsidePlaylists_Plays()
    {
        if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
        {
            return;
        }

        using var directory = new TempDirectory();
        using var downloader = new HttpFileDownloader();
        var runner = new ProcessRunner();
        using var tools = new ExternalToolManager(directory.Combine("tools"), runner, downloader);
        using var ytDlp = new YtDlpRunner(tools, runner);
        var cache = new YouTubeAudioCache(directory.Combine("cache"));
        using var youTube = new YouTubeMediaResolver(ytDlp, cache, () => long.MaxValue);
        var importer = new YouTubeTrackImporter(ytDlp, () => YouTubePlaylistLinkMode.WholePlaylist, cache);

        var imported = await importer.ImportAsync(ShortVideoUrl).WaitAsync(Timeout);
        var track = Assert.Single(imported.Tracks);

        var logs = new ConcurrentQueue<string>();
        using var engine = new AudioEngine(new FakeAudioOutputFactory(), TimeProvider.System);
        var settings = new SettingsService(new SettingsCatalog(PlaybackSettings.All), new FakeSettingsStore());
        await using var player = new PlayerController(
            engine,
            new MediaResolverChain([LocalFileMediaResolver.Instance, youTube]),
            new NextTrackSelector(new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance)),
            settings,
            TimeProvider.System,
            new PlayerStartup(new PlaylistSet([new Playlist(PlaylistId.New(), "Playlist", [])]), PlaybackSessionState.Initial),
            logger: new ListLogger<PlayerController>(logs));

        player.PlayTrack(track);
        var deadline = DateTime.UtcNow + Timeout;
        var sawLoading = false;
        while (DateTime.UtcNow < deadline)
        {
            var status = player.Snapshot.Status;
            sawLoading |= status == PlayerStatus.Loading;
            if (status == PlayerStatus.Playing || (sawLoading && status == PlayerStatus.Stopped))
            {
                break;
            }

            await Task.Delay(50);
        }

        foreach (var line in logs)
        {
            testOutput.WriteLine(line);
        }

        Assert.Equal(PlayerStatus.Playing, player.Snapshot.Status);
        await settings.DisposeAsync();
    }

    private sealed class ListLogger<T>(ConcurrentQueue<string> lines) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            lines.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");
        }
    }
}
