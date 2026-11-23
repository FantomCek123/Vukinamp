using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Izbor fonta iz instaliranih (padajući spisak u Preferences). Izabran font koji više nije instaliran ostaje izabran
/// (sa oznakom), a program dotle crta podrazumevanim (<see cref="InstalledFonts.Resolve"/>).
/// </summary>
public abstract class FontFamilySetting : DynamicChoiceSetting
{
    public const string NotInstalledSuffix = " (not installed)";

    private readonly Func<IReadOnlyList<string>> _listFamilies;

    protected FontFamilySetting(
        string key,
        SettingGroup group,
        string displayName,
        string description,
        int order,
        Func<IReadOnlyList<string>>? listFamilies = null)
        : base(key, group, displayName, InstalledFonts.DefaultFamily, description, order)
    {
        _listFamilies = listFamilies ?? (() => InstalledFonts.Names);
    }

    public override IReadOnlyList<SettingChoice> GetChoices(string currentValue)
    {
        ArgumentNullException.ThrowIfNull(currentValue);

        var families = _listFamilies();
        var choices = new List<SettingChoice>(families.Count + 1);
        var isListed = false;
        foreach (var family in families)
        {
            choices.Add(SettingChoice.Of(family, family));
            isListed |= string.Equals(family, currentValue, StringComparison.OrdinalIgnoreCase);
        }

        if (!isListed && currentValue.Length > 0)
        {
            choices.Add(SettingChoice.Of(currentValue, currentValue + NotInstalledSuffix));
        }

        return choices;
    }
}
