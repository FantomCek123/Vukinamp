using VuknamP.Core.Settings;
using VuknamP.Playback.Failures;

namespace VuknamP.Playback.Settings;

/// <summary>Posle koliko neuspelih pesama zaredom plejer pauzira.</summary>
public sealed class PauseAfterFailuresSetting : IntegerSetting
{
    private PauseAfterFailuresSetting()
        : base(
            key: "errors.pauseAfterFailures",
            group: SettingGroups.RepeatAndErrors,
            displayName: "Pauza posle neuspeha",
            defaultValue: TrackFailureOptions.DefaultConsecutiveFailures,
            min: TrackFailureOptions.MinConsecutiveFailures,
            max: TrackFailureOptions.MaxConsecutiveFailures,
            description: "Posle toliko neuspelih pesama zaredom plejer pauzira i prikazuje poruku. 0 isključuje pravilo: plejer samo preskače.",
            order: 20,
            unit: "pesama")
    {
    }

    public static PauseAfterFailuresSetting Instance { get; } = new();
}
