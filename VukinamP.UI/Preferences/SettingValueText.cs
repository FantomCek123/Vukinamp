using System.Globalization;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>Vrednost podešavanja kao tekst za korisnika (npr. podrazumevana vrednost ispod kontrole).</summary>
public static class SettingValueText
{
    public const string On = "On";
    public const string Off = "Off";
    public const string NoFolders = "No folders";

    private const string UnitSeparator = " ";

    public static string Format(ISettingDefinition definition, object value, IFormatProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(value);
        provider ??= CultureInfo.CurrentCulture;

        return (definition, value) switch
        {
            (_, bool flag) => flag ? On : Off,
            (IIntegerSetting { Unit: { Length: > 0 } unit }, int number) => number.ToString(provider) + UnitSeparator + unit,
            (_, int number) => number.ToString(provider),
            (_, TimeSpan duration) => DurationText.Format(duration, provider),
            (_, FolderList { Count: 0 }) => NoFolders,
            (_, FolderList folders) => folders.ToString(),
            (IChoiceSetting choice, _) => choice.Choices.FirstOrDefault(c => Equals(c.Value, value))?.DisplayName
                ?? Convert.ToString(value, provider) ?? string.Empty,
            (IDynamicChoiceSetting choice, string text) => choice.GetChoices(text).FirstOrDefault(c => Equals(c.Value, text))?.DisplayName
                ?? text,
            _ => Convert.ToString(value, provider) ?? string.Empty,
        };
    }
}
