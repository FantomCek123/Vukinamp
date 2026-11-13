using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Podešavanja prozora i Windows integracije; composition root ih dodaje u katalog uz podešavanja plejera.</summary>
public static class UiSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        ShowQueueSetting.Instance,
        FileAssociationSetting.Instance,
    ];
}
