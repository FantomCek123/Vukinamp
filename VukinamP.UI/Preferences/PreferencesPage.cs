using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Jedna strana dijaloga podešavanja: grupa podešavanja iz kataloga (<see cref="Group"/>) ili posebna strana
/// bez podešavanja (npr. spisak prečica), prepoznata po <see cref="Id"/>.
/// </summary>
public sealed record PreferencesPage(string Id, string Title, SettingGroup? Group)
{
    public bool HasSettings => Group is not null;
}
