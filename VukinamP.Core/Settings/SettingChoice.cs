namespace VukinamP.Core.Settings;

/// <summary>Jedna ponuđena vrednost u podešavanju tipa izbor.</summary>
public sealed record SettingChoice(object Value, string DisplayName)
{
    public static SettingChoice Of<T>(T value, string displayName)
        where T : notnull =>
        new(value, displayName);
}
