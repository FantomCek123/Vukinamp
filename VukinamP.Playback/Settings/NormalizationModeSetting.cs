using VukinamP.Core.Settings;
using VukinamP.Playback.Normalization;

namespace VukinamP.Playback.Settings;

/// <summary>Na šta se izjednačava glasnoća sledeće pesme: prethodna pesma ili zajednički cilj.</summary>
public sealed class NormalizationModeSetting : ChoiceSetting<NormalizationMode>
{
    private const int DisplayOrder = 15;

    private NormalizationModeSetting()
        : base(
            key: "sound.normalizationMode",
            group: SettingGroups.Sound,
            displayName: "Match loudness to",
            defaultValue: NormalizationOptions.DefaultMode,
            choices:
            [
                SettingChoice.Of(NormalizationMode.MatchPrevious, "The previous track"),
                SettingChoice.Of(NormalizationMode.Target, "The target loudness"),
            ],
            description: "The previous track: the next track sounds as loud as the one before it (after a quiet track, "
                + "the next one is quiet too), so there is no sudden jump. The target loudness: every track is brought "
                + "to the target below.",
            order: DisplayOrder)
    {
    }

    public static NormalizationModeSetting Instance { get; } = new();

    public override bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(NormalizationEnabledSetting.Instance) is true;
    }
}
