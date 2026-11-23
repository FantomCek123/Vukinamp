using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Šta plejer radi pri pokretanju programa: ništa ili odmah svira poslednju pesmu. Pokretanje sa fajlovima ("Open
/// with", dvoklik na pesmu) uvek pušta te fajlove, bez obzira na ovo podešavanje.
/// </summary>
public sealed class StartupActionSetting : ChoiceSetting<StartupAction>
{
    private const int DisplayOrder = 20;

    private StartupActionSetting()
        : base(
            key: "other.startupAction",
            group: SettingGroups.Other,
            displayName: "When VukinamP starts",
            defaultValue: StartupAction.Nothing,
            choices:
            [
                SettingChoice.Of(StartupAction.Nothing, "Do nothing"),
                SettingChoice.Of(StartupAction.Play, "Start playing"),
            ],
            description: "\"Start playing\" continues the last track right away (from where it stopped, if "
                + "\"Resume last track position on startup\" is on). Opening files with VukinamP always plays those files.",
            order: DisplayOrder)
    {
    }

    public static StartupActionSetting Instance { get; } = new();
}
