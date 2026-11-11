using Microsoft.Extensions.Time.Testing;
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
using VuknamP.Sources.Resolving;
using VuknamP.Tests.Infrastructure;
using VuknamP.Tests.Settings;

namespace VuknamP.Tests.Audio;

/// <summary>
/// Kontroler sa pravim audio engine-om i pravim fajlovima, a lažnim izlazom: test čita zvuk kao audio nit i pomera
/// lažno vreme (održavanje engine-a, tajmer kontrolera). Proverava da kraj pesme u engine-u pokreće sledeću.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "xUnit 2 zatvara asinhrone resurse test klase preko IAsyncLifetime, ne preko IAsyncDisposable.")]
public sealed class PlayerWithAudioEngineTests : IAsyncLifetime
{
    private const int ReadBlockFrames = 4_800;
    private const int MaxRounds = 200;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly string[] FileNames = ["prva.wav", "druga.wav"];

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new();
    private readonly AudioEngine _engine;
    private readonly SettingsService _settings;
    private readonly PlayerController _player;
    private readonly Playlist _playlist;

    public PlayerWithAudioEngineTests()
    {
        var tracks = FileNames.Select(name =>
        {
            var path = _directory.Combine(name);
            AudioTestFiles.WriteWav(path);
            return new Track(LocalFileLocation.FromPath(path));
        });

        _playlist = new Playlist(PlaylistId.New(), "Test", tracks);
        _engine = new AudioEngine(_factory, _time);
        _settings = new SettingsService(new SettingsCatalog(PlaybackSettings.All), new FakeSettingsStore(), _time);
        _player = new PlayerController(
            _engine,
            new MediaResolverChain([LocalFileMediaResolver.Instance]),
            new NextTrackSelector(new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance)),
            _settings,
            _time,
            new PlayerStartup(new PlaylistSet([_playlist]), PlaybackSessionState.Initial));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _player.DisposeAsync();
        _engine.Dispose();
        await _settings.DisposeAsync();
        _directory.Dispose();
    }

    [Fact]
    public async Task EndOfTrack_StartsNextTrackAndThenStops()
    {
        _player.Play();
        await WaitUntilAsync(() => _player.Snapshot.Status == PlayerStatus.Playing);
        Assert.Equal("prva", _player.Snapshot.Track!.DisplayTitle);

        await PlayUntilAsync(() => _player.Snapshot.Track?.DisplayTitle == "druga" && _player.Snapshot.Status == PlayerStatus.Playing);
        await PlayUntilAsync(() => _player.Snapshot.Status == PlayerStatus.Stopped);

        var history = _player.GetSessionState().Selection.History.Entries.Select(track => track.DisplayTitle);
        Assert.Equal(["prva", "druga"], history);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    [Fact]
    public async Task Seek_MovesPositionOfPlayingTrack()
    {
        _player.Play();
        await WaitUntilAsync(() => _player.Snapshot.Status == PlayerStatus.Playing);

        _player.Seek(TimeSpan.FromSeconds(0.5));
        await WaitUntilAsync(() => !_player.Snapshot.IsSeeking && _player.Snapshot.Position >= TimeSpan.FromSeconds(0.5));

        Assert.Equal("prva", _player.Snapshot.Track!.DisplayTitle);
    }

    /// <summary>Čita zvuk i pomera vreme dok uslov ne bude ispunjen.</summary>
    private async Task PlayUntilAsync(Func<bool> condition)
    {
        var bytes = new byte[ReadBlockFrames * 2 * sizeof(float)];
        for (var round = 0; round < MaxRounds && !condition(); round++)
        {
            _factory.Current.Source!.Read(bytes, 0, bytes.Length);
            _time.Advance(AudioEngine.MaintenanceInterval);
            await _player.FlushAsync();

            // Priprema u engine-u radi u pozadini; kratka pauza joj daje vremena.
            await Task.Delay(1);
        }

        Assert.True(condition(), "Plejer nije stigao u očekivano stanje.");
    }

    private async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
        {
            await Task.Delay(1, timeout.Token);
            await _player.FlushAsync();
        }
    }
}
