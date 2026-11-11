using VuknamP.Audio.Decks;
using VuknamP.Audio.Dsp;

namespace VuknamP.Audio.Engine;

/// <summary>Parametri engine-a; važe od pravljenja engine-a.</summary>
public sealed record AudioEngineOptions
{
    public static readonly TimeSpan MinFadeDuration = TimeSpan.Zero;
    public static readonly TimeSpan MaxFadeDuration = TimeSpan.FromSeconds(2);

    /// <summary>Kratak fade za ručni Next, Prev, Seek i Stop, da ne klikne.</summary>
    public static readonly TimeSpan DefaultManualFadeDuration = TimeSpan.FromMilliseconds(300);

    /// <summary>Fade za pauzu i nastavak; kraći od ručnog, da pauza deluje odmah.</summary>
    public static readonly TimeSpan DefaultPauseFadeDuration = TimeSpan.FromMilliseconds(150);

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

    private static TimeSpan ValidateFade(TimeSpan value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, MinFadeDuration);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxFadeDuration);
        return value;
    }
}
