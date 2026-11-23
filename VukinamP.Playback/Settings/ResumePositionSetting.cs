using VukinamP.Core.Settings;

namespace VukinamP.Playback.Settings;

/// <summary>
/// Da li Play posle pokretanja programa nastavlja poslednju pesmu od mesta gde je stala. Isključeno: ista pesma kreće
/// od početka (pozicija se i dalje pamti, pa ponovno uključivanje važi od sledećeg pokretanja).
/// </summary>
public sealed class ResumePositionSetting : BooleanSetting
{
    private ResumePositionSetting()
        : base(
            key: "player.resumePosition",
            group: SettingGroups.Player,
            displayName: "Resume last track position on startup",
            defaultValue: true,
            description: "When VukinamP starts, Play continues the last track from where it stopped. When off, the last "
                + "track starts from the beginning.",
            order: 20)
    {
    }

    public static ResumePositionSetting Instance { get; } = new();
}
