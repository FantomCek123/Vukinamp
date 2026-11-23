using VukinamP.Core.Settings;
using VukinamP.Playback.Session;

namespace VukinamP.Playback.Settings;

/// <summary>Koliko često se čuva stanje sesije.</summary>
public sealed class SessionSaveIntervalSetting : DurationSetting
{
    public static readonly TimeSpan IntervalIncrement = TimeSpan.FromSeconds(5);

    private SessionSaveIntervalSetting()
        : base(
            key: "player.sessionSaveInterval",
            group: SettingGroups.Player,
            displayName: "Session save interval",
            defaultValue: SessionSaveOptions.DefaultInterval,
            min: SessionSaveOptions.MinInterval,
            max: SessionSaveOptions.MaxInterval,
            increment: IntervalIncrement,
            description: "How often the session and transition state is written to disk, so a crash does not lose progress.",
            order: 30)
    {
    }

    public static SessionSaveIntervalSetting Instance { get; } = new();
}
