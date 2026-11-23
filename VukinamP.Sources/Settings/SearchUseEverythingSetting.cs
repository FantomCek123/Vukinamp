using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Da li pretraga koristi program Everything (voidtools) kad je pokrenut.</summary>
public sealed class SearchUseEverythingSetting : BooleanSetting
{
    private const int DisplayOrder = 20;

    private SearchUseEverythingSetting()
        : base(
            key: "search.useEverything",
            group: SettingGroups.Search,
            displayName: "Use Everything when it is running",
            defaultValue: true,
            description: "Everything (voidtools.com) answers instantly from its own index of all drives. Without it, VukinamP reads the local and USB drives itself while the Search window is open (the first time takes a few seconds; the index is kept for the next time).",
            order: DisplayOrder)
    {
    }

    public static SearchUseEverythingSetting Instance { get; } = new();
}
