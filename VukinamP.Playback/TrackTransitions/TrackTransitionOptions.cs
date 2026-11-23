namespace VukinamP.Playback.TrackTransitions;

/// <summary>
/// Prelaz između pesama: crossfade zadate dužine ili gapless. Pravi se iz podešavanja pri svakom korišćenju
/// (<c>GetTrackTransitionOptions</c>), pa promena važi odmah.
/// </summary>
public sealed record TrackTransitionOptions
{
    public const TrackTransitionMode DefaultMode = TrackTransitionMode.Crossfade;

    public static readonly TimeSpan MinCrossfadeDuration = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan MaxCrossfadeDuration = TimeSpan.FromSeconds(12);
    public static readonly TimeSpan DefaultCrossfadeDuration = TimeSpan.FromSeconds(5);

    public static TrackTransitionOptions Default { get; } = new();

    public TrackTransitionMode Mode
    {
        get;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Nepoznat način prelaza između pesama.");
            }

            field = value;
        }
    } = DefaultMode;

    /// <summary>Dužina crossfade-a; uz <see cref="TrackTransitionMode.Gapless"/> se ne koristi, ali se pamti.</summary>
    public TimeSpan CrossfadeDuration
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinCrossfadeDuration);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxCrossfadeDuration);
            field = value;
        }
    } = DefaultCrossfadeDuration;

    /// <summary>Koliko se kraj pesme preklapa sa početkom sledeće; nula je gapless.</summary>
    public TimeSpan Overlap => Mode == TrackTransitionMode.Crossfade ? CrossfadeDuration : TimeSpan.Zero;
}
