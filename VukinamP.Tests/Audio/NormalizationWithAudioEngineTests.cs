using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using NAudio.Wave;
using VukinamP.Audio.Engine;
using VukinamP.Audio.Loudness;
using VukinamP.Core.Loudness;
using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Loudness;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Normalization;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Settings;
using VukinamP.Sources.Resolving;
using VukinamP.Tests.Infrastructure;
using VukinamP.Tests.Settings;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Normalizacija od početka do kraja: kontroler, pravo merenje WAV fajlova (sinus poznate glasnoće), keš na disku i
/// pravi engine sa lažnim izlazom. Tiha pesma (−30 LUFS) se pojačava za najviše 12 dB, glasna (−8 LUFS) utišava za
/// 10 dB, do cilja od −18 LUFS.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "xUnit 2 zatvara asinhrone resurse test klase preko IAsyncLifetime, ne preko IAsyncDisposable.")]
public sealed class NormalizationWithAudioEngineTests : IAsyncLifetime
{
    private const int Rate = 48_000;
    private const int Seconds = 3;
    private const int ReadBlockFrames = 4_800;
    private const double QuietLevel = -30;
    private const double LoudLevel = -8;
    private const double QuietGain = 12;
    private const double LoudGain = -10;
    private const double Precision = 0.1;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan GainRamp = TimeSpan.FromMilliseconds(100);

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeAudioOutputFactory _factory = new() { SampleRate = Rate };
    private readonly AudioEngine _engine;
    private readonly SettingsService _settings;
    private readonly LoudnessService _loudness;
    private readonly PlayerController _player;

    public NormalizationWithAudioEngineTests()
    {
        var quiet = WriteSine("tiha.wav", QuietLevel);
        var loud = WriteSine("glasna.wav", LoudLevel);
        var playlist = new Playlist(PlaylistId.New(), "Test", [new Track(LocalFileLocation.FromPath(quiet)), new Track(LocalFileLocation.FromPath(loud))]);

        _engine = new AudioEngine(_factory, _time, new AudioEngineOptions { TrackGainRampDuration = GainRamp });
        _settings = new SettingsService(new SettingsCatalog(PlaybackSettings.All), new FakeSettingsStore(), _time);
        _loudness = new LoudnessService(LoudnessAnalyzer.Instance, CacheFile, _time);
        _player = new PlayerController(
            _engine,
            new MediaResolverChain([LocalFileMediaResolver.Instance]),
            new NextTrackSelector(new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance)),
            _settings,
            _time,
            new PlayerStartup(new PlaylistSet([playlist]), PlaybackSessionState.Initial),
            loudness: _loudness);

        // Normalizacija na cilj, uz slajder na pola: tamo je ispravka tačna (na vrhu je po definiciji nema).
        _settings.Set(NormalizationModeSetting.Instance, NormalizationMode.Target);
        _player.SetVolume(Volume);
    }

    // Slajder na pola: glavno pojačanje je 0,5³ (kubna kriva).
    private const float Volume = 0.5f;

    private string CacheFile => _directory.Combine("loudness.json");

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _player.DisposeAsync();
        await _loudness.DisposeAsync();
        _engine.Dispose();
        await _settings.DisposeAsync();
        _directory.Dispose();
    }

    [Fact]
    public async Task UnmeasuredTrack_StartsAtZeroThenReachesGain_NextTrackIsReadyBeforeItStarts()
    {
        _player.Play();
        await WaitUntilAsync(() => _engine.CurrentTrack is not null);
        var quiet = _engine.CurrentTrack!;

        // Merenje traje dok pesma svira; kad stigne, pojačanje se glatko menja.
        await WaitUntilAsync(() => Math.Abs(quiet.GainDecibels - QuietGain) < Precision);

        // Pesma je kraća od vremena za učitavanje unapred: prvi otkucaj priprema i zakazuje sledeću, sa izmerenim pojačanjem.
        _time.Advance(PlayerController.TickInterval);
        await WaitUntilAsync(() => _engine.ScheduledTrack is { } next && Math.Abs(next.GainDecibels - LoudGain) < Precision);
        Assert.Equal(2, _loudness.Count);
    }

    [Fact]
    public async Task QuietTrack_OutputIsBoostedToTargetLevel()
    {
        _player.Play();
        await WaitUntilAsync(() => _engine.CurrentTrack is { } track && Math.Abs(track.GainDecibels - QuietGain) < Precision);

        // Posle rampe: vrh sinusa −30 dBFS + 12 dB = −18 dBFS, puta glavno pojačanje slajdera.
        ReadOutput(Rate / 2);
        var output = ReadOutput(Rate / 2);

        var peak = output.Max(Math.Abs);
        Assert.Equal(Math.Pow(10, (QuietLevel + QuietGain) / 20) * Math.Pow(Volume, 3), peak, 0.001);
    }

    [Fact]
    public async Task MeasuredFiles_AreSavedAndNotMeasuredAgain()
    {
        _player.Play();
        await WaitUntilAsync(() => _engine.CurrentTrack is { } track && Math.Abs(track.GainDecibels - QuietGain) < Precision);
        await _loudness.SaveAsync();

        await using var next = new LoudnessService(new ThrowingAnalyzer(), CacheFile, _time);
        Assert.Equal(1, await next.LoadAsync());

        var loudness = await next.GetLoudnessAsync(new PlayableMedia(_directory.Combine("tiha.wav"))).WaitAsync(Timeout);
        Assert.Equal(QuietLevel, loudness!.IntegratedLoudness!.Value, Precision);
    }

    private string WriteSine(string name, double level)
    {
        var path = _directory.Combine(name);
        var amplitude = Math.Pow(10, level / 20);
        var frames = Rate * Seconds;
        var samples = new float[frames * 2];
        for (var frame = 0; frame < frames; frame++)
        {
            var value = (float)(amplitude * Math.Sin(2 * Math.PI * 1_000 * frame / Rate));
            samples[frame * 2] = value;
            samples[(frame * 2) + 1] = value;
        }

        using var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(Rate, 2));
        writer.WriteSamples(samples, 0, samples.Length);
        return path;
    }

    /// <summary>Čita izlaz kao audio nit.</summary>
    private float[] ReadOutput(int frames)
    {
        var result = new float[frames * 2];
        var bytes = new byte[ReadBlockFrames * 2 * sizeof(float)];

        for (var done = 0; done < frames; done += ReadBlockFrames)
        {
            var count = Math.Min(ReadBlockFrames, frames - done) * 2 * sizeof(float);
            _factory.Current.Source!.Read(bytes, 0, count);
            MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, count)).CopyTo(result.AsSpan(done * 2));
        }

        return result;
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

    /// <summary>Merač koji ne sme da bude pozvan: sve mora da dođe iz keša.</summary>
    private sealed class ThrowingAnalyzer : ILoudnessAnalyzer
    {
        public TrackLoudness Analyze(string filePath, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Fajl je već izmeren; ne sme da se meri ponovo.");
    }
}
