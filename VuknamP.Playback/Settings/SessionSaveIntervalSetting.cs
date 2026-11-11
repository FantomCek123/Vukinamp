using VuknamP.Core.Settings;
using VuknamP.Playback.Session;

namespace VuknamP.Playback.Settings;

/// <summary>Koliko često se čuva stanje sesije.</summary>
public sealed class SessionSaveIntervalSetting : DurationSetting
{
    public static readonly TimeSpan IntervalIncrement = TimeSpan.FromSeconds(5);

    private SessionSaveIntervalSetting()
        : base(
            key: "player.sessionSaveInterval",
            group: SettingGroups.Player,
            displayName: "Interval čuvanja sesije",
            defaultValue: SessionSaveOptions.DefaultInterval,
            min: SessionSaveOptions.MinInterval,
            max: SessionSaveOptions.MaxInterval,
            increment: IntervalIncrement,
            description: "Na koliko se stanje sesije i tranzicije upisuje na disk, da pad programa ne izbriše napredak.",
            order: 30)
    {
    }

    public static SessionSaveIntervalSetting Instance { get; } = new();
}
