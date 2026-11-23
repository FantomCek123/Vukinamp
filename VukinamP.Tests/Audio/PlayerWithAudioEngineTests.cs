using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Engine;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Settings;
using VukinamP.Playback.TrackTransitions;
using VukinamP.Sources.Resolving;
using VukinamP.Tests.Infrastructure;
using VukinamP.Tests.Settings;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Kontroler sa pravim audio engine-om i pravim fajlovima, a lažnim izlazom: test čita zvuk kao audio nit i pomera
/// lažno vreme (održavanje engine-a, tajmer kontrolera). Proverava da kraj pesme u engine-u pokreće sledeću, bez
/// pauze (gapless) ili sa pretapanjem. Izlaz radi u frekvenciji fajlova, pa se uzorci ne menjaju resamplerom.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "xUnit 2 zatvara asinhrone resurse test klase preko IAsyncLifetime, ne preko IAsyncDisposable.")]
public sealed class PlayerWithAudioEngineTests : IAsyncLifetime
{
    private const int ReadBlockFrames = 4_800;
    private const int MaxRounds = 200;
    private const int ExtraRounds = 3;
    private const float SilenceLevel = 1e-4f;

    // Dozvoljeno odstupanje dužine zvuka i najduža tišina usred zvuka (prvi uzorak sinusa je nula).
    private const int SpanToleranceFrames = 10;
    private const int MaxSilentFrames = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly string[] FileNames = ["prva.wav", "druga.wav"];

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new() { SampleRate = AudioTestFiles.SampleRate };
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

    [Fact]
    public async Task Gapless_SecondFileFollowsFirstWithoutSilence()
    {
        _settings.Set(TrackTransitionModeSetting.Instance, TrackTransitionMode.Gapless);

        var output = await PlayBothFilesAsync();

        // Dve pesme od po sekundu, jedna odmah posle druge.
        var (first, last) = FindSound(output);
        Assert.InRange(last - first + 1, (2 * FileFrames) - SpanToleranceFrames, (2 * FileFrames) + SpanToleranceFrames);
        Assert.InRange(LongestSilence(output, first, last), 0, MaxSilentFrames);
        Assert.Equal(["prva", "druga"], _player.GetSessionState().Selection.History.Entries.Select(track => track.DisplayTitle));
        Assert.Equal(0, _engine.UnderrunCount);
    }

    [Fact]
    public async Task Crossfade_FilesOverlapByHalfOfShorterFile()
    {
        var output = await PlayBothFilesAsync();

        // Podrazumevani crossfade (5 s) je duži od pesama, pa pretapanje traje pola pesme.
        var expected = (2 * FileFrames) - (FileFrames / 2);
        var (first, last) = FindSound(output);
        Assert.InRange(last - first + 1, expected - SpanToleranceFrames, expected + SpanToleranceFrames);
        Assert.InRange(LongestSilence(output, first, last), 0, MaxSilentFrames);
        Assert.Equal(0, _engine.UnderrunCount);
    }

    private static int FileFrames => (int)(AudioTestFiles.SampleRate * AudioTestFiles.Duration.TotalSeconds);

    private static bool IsSilent(float[] output, int frame) =>
        Math.Abs(output[frame * 2]) < SilenceLevel && Math.Abs(output[(frame * 2) + 1]) < SilenceLevel;

    private static (int First, int Last) FindSound(float[] output)
    {
        var frames = output.Length / 2;
        var first = Enumerable.Range(0, frames).First(frame => !IsSilent(output, frame));
        var last = Enumerable.Range(0, frames).Last(frame => !IsSilent(output, frame));
        return (first, last);
    }

    private static int LongestSilence(float[] output, int first, int last)
    {
        var longest = 0;
        var run = 0;
        for (var frame = first; frame <= last; frame++)
        {
            run = IsSilent(output, frame) ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }

    /// <summary>
    /// Pušta prvu pesmu, sačeka da kontroler učita i zakaže drugu (pesme su kraće od vremena za učitavanje unapred,
    /// pa to radi prvi otkucaj tajmera), pa čita zvuk dok plejer ne stane.
    /// </summary>
    private async Task<float[]> PlayBothFilesAsync()
    {
        _player.Play();
        await WaitUntilAsync(() => _player.Snapshot.Status == PlayerStatus.Playing);
        _time.Advance(PlayerController.TickInterval);
        await WaitUntilAsync(() => _engine.ScheduledTrack is not null);

        var output = new List<float>();
        var bytes = new byte[ReadBlockFrames * 2 * sizeof(float)];
        var extra = 0;

        for (var round = 0; round < MaxRounds && extra < ExtraRounds; round++)
        {
            _factory.Current.Source!.Read(bytes, 0, bytes.Length);
            output.AddRange(MemoryMarshal.Cast<byte, float>(bytes));
            _time.Advance(AudioEngine.MaintenanceInterval);
            await _player.FlushAsync();

            if (_player.Snapshot.Status == PlayerStatus.Stopped)
            {
                extra++;
            }

            await Task.Delay(1);
        }

        Assert.Equal(PlayerStatus.Stopped, _player.Snapshot.Status);
        return [.. output];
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
