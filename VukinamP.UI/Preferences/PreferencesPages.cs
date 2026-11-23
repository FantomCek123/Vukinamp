using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Strane dijaloga: po jedna za svaku grupu iz kataloga (redosledom grupa), pa posebne strane. Nova grupa ili novo
/// podešavanje se pojavi samo; nova posebna strana se dodaje ovde i u <see cref="PreferencesForm"/>.
/// </summary>
public static class PreferencesPages
{
    public const string ShortcutsId = "shortcuts";
    public const string ShortcutsTitle = "Keyboard shortcuts";

    public static IReadOnlyList<PreferencesPage> Create(SettingsCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return
        [
            .. catalog.Groups.Select(group => new PreferencesPage(group.Id, group.DisplayName, group)),
            new PreferencesPage(ShortcutsId, ShortcutsTitle, Group: null),
        ];
    }
}
