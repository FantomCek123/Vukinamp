using VukinamP.Core.Settings;
using VukinamP.Playback.Failures;
using VukinamP.Playback.Normalization;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Session;
using VukinamP.Playback.TrackTransitions;
using VukinamP.Playback.Transitions;

namespace VukinamP.Playback.Settings;

/// <summary>
/// Podešavanja ovog projekta i njihovo pretvaranje u parametre komponenti. Composition root dodaje
/// <see cref="All"/> u <see cref="SettingsCatalog"/>, a komponente dobijaju opcije pri svakom korišćenju,
/// pa promena podešavanja važi odmah.
/// </summary>
public static class PlaybackSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        TransitionDurationSetting.Instance,
        TransitionSharpnessSetting.Instance,
        TransitionCurveSetting.Instance,
        TrackTransitionModeSetting.Instance,
        CrossfadeDurationSetting.Instance,
        NormalizationEnabledSetting.Instance,
        NormalizationModeSetting.Instance,
        NormalizationTargetSetting.Instance,
        NormalizationMaxBoostSetting.Instance,
        AntiRepeatCountSetting.Instance,
        PauseAfterFailuresSetting.Instance,
        SessionSaveIntervalSetting.Instance,
        SeekStepSetting.Instance,
        ResumePositionSetting.Instance,
    ];

    /// <summary>Kriva, trajanje i naglost prelaza.</summary>
    public static TransitionSchedule GetTransitionSchedule(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new TransitionSchedule
        {
            Curve = TransitionCurves.Create(settings.GetValue(TransitionCurveSetting.Instance)),
            Duration = settings.GetValue(TransitionDurationSetting.Instance),
            Options = new TransitionCurveOptions { Sharpness = settings.GetValue(TransitionSharpnessSetting.Instance) },
        };
    }

    /// <summary>Prelaz između pesama: crossfade ili gapless, i dužina crossfade-a.</summary>
    public static TrackTransitionOptions GetTrackTransitionOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new TrackTransitionOptions
        {
            Mode = settings.GetValue(TrackTransitionModeSetting.Instance),
            CrossfadeDuration = settings.GetValue(CrossfadeDurationSetting.Instance),
        };
    }

    /// <summary>Normalizacija glasnoće: uključena ili ne, na šta se izjednačava, cilj i najveće pojačanje.</summary>
    public static NormalizationOptions GetNormalizationOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new NormalizationOptions
        {
            IsEnabled = settings.GetValue(NormalizationEnabledSetting.Instance),
            Mode = settings.GetValue(NormalizationModeSetting.Instance),
            TargetLoudness = settings.GetValue(NormalizationTargetSetting.Instance),
            MaxBoost = settings.GetValue(NormalizationMaxBoostSetting.Instance),
        };
    }

    public static TrackOrderOptions GetTrackOrderOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new TrackOrderOptions { AntiRepeatCount = settings.GetValue(AntiRepeatCountSetting.Instance) };
    }

    public static TrackFailureOptions GetTrackFailureOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new TrackFailureOptions { PauseAfterConsecutiveFailures = settings.GetValue(PauseAfterFailuresSetting.Instance) };
    }

    /// <summary>Za koliko strelice levo i desno premotavaju pesmu.</summary>
    public static TimeSpan GetSeekStep(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetValue(SeekStepSetting.Instance);
    }

    /// <summary>Da li Play posle pokretanja nastavlja poslednju pesmu od zapamćene pozicije.</summary>
    public static bool GetResumePositionOnStartup(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetValue(ResumePositionSetting.Instance);
    }

    public static SessionSaveOptions GetSessionSaveOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new SessionSaveOptions { Interval = settings.GetValue(SessionSaveIntervalSetting.Instance) };
    }
}
