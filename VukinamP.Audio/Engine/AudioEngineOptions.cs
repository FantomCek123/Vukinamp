using VukinamP.Audio.Decks;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Dsp;

namespace VukinamP.Audio.Engine;

/// <summary>Parametri engine-a; važe od pravljenja engine-a.</summary>
public sealed record AudioEngineOptions
{
    public static readonly TimeSpan MinFadeDuration = TimeSpan.Zero;
    public static readonly TimeSpan MaxFadeDuration = TimeSpan.FromSeconds(2);

    /// <summary>Kratak fade za ručni Next, Prev, Seek i Stop, da ne klikne.</summary>
    public static readonly TimeSpan DefaultManualFadeDuration = TimeSpan.FromMilliseconds(300);

    /// <summary>Fade za pauzu i nastavak; kraći od ručnog, da pauza deluje odmah.</summary>
    public static readonly TimeSpan DefaultPauseFadeDuration = TimeSpan.FromMilliseconds(150);

    public static readonly TimeSpan MinTrackGainRampDuration = TimeSpan.Zero;
    public static readonly TimeSpan MaxTrackGainRampDuration = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Koliko traje promena pojačanja pesme dok svira (glasnoća izmerena tek posle početka, promena podešavanja
    /// normalizacije): dovoljno sporo da se čuje kao blago utišavanje ili pojačavanje, a ne kao skok.
    /// </summary>
    public static readonly TimeSpan DefaultTrackGainRampDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Koliko bafer deck-a mora da bude veći od crossfade-a: dekoder stigne do kraja pesme dok je u baferu još bar
    /// crossfade zvuka, pa se tačan kraj zna pre početka prelaza (i uz malo zaostajanja dekodera).
    /// </summary>
    public static readonly TimeSpan CrossfadeBufferMargin = TimeSpan.FromSeconds(1);

    /// <summary>Najduži crossfade: uz rezervu mora da stane u najveći bafer deck-a.</summary>
    public static readonly TimeSpan MaxCrossfadeDuration = DeckOptions.MaxBufferDuration - CrossfadeBufferMargin;

    public static AudioEngineOptions Default { get; } = new();

    public TimeSpan ManualFadeDuration
    {
        get;
        init => field = ValidateFade(value);
    } = DefaultManualFadeDuration;

    public TimeSpan PauseFadeDuration
    {
        get;
        init => field = ValidateFade(value);
    } = DefaultPauseFadeDuration;

    /// <summary>Koliko traje promena pojačanja pesme (normalizacija) dok se pesma čuje.</summary>
    public TimeSpan TrackGainRampDuration
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinTrackGainRampDuration);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxTrackGainRampDuration);
            field = value;
        }
    } = DefaultTrackGainRampDuration;

    /// <summary>Bafer i predpunjenje svakog deck-a.</summary>
    public DeckOptions Deck
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DeckOptions.Default;

    public LimiterOptions Limiter
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = LimiterOptions.Default;

    /// <summary>
    /// Izlazni uređaj pri pokretanju (Id iz podešavanja); null ili prazno je podrazumevani Windows uređaj. Po njemu se
    /// bira i frekvencija miksera. Kasnije se menja preko <see cref="AudioEngine.OutputDeviceId"/>.
    /// </summary>
    public string? OutputDeviceId
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>
    /// Kako se otvara lokalni fajl pesme (<see cref="Core.Engine.IPlaybackEngine.PrepareAsync"/>): Media Foundation, a
    /// uz FFmpeg i formati koje Windows ne ume. Podrazumevano samo Media Foundation.
    /// </summary>
    public LocalAudioFileOpener FileOpener
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = LocalAudioFileOpener.MediaFoundationOnly;

    private static TimeSpan ValidateFade(TimeSpan value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, MinFadeDuration);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxFadeDuration);
        return value;
    }
}
