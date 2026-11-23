namespace VukinamP.Core.Settings;

/// <summary>Skraćenice nad <see cref="ISettings.Apply"/> za jedno ili više podešavanja.</summary>
public static class SettingsExtensions
{
    public static SettingsApplyResult Set<T>(this ISettings settings, ISettingDefinition<T> definition, T value)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Apply([SettingAssignment.Create(definition, value)]);
    }

    public static SettingsApplyResult Reset(this ISettings settings, ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Apply([SettingAssignment.ToDefault(definition)]);
    }

    public static SettingsApplyResult Reset(this ISettings settings, IEnumerable<ISettingDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(definitions);
        return settings.Apply(definitions.Select(SettingAssignment.ToDefault));
    }

    /// <summary>Da li podešavanje ima uticaja uz trenutne vrednosti (vidi <see cref="ISettingDefinition.IsEnabled"/>).</summary>
    public static bool IsEnabled(this ISettings settings, ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(definition);
        return definition.IsEnabled(settings.GetValueObject);
    }

    /// <summary>Vraća sva podešavanja iz kataloga na podrazumevane vrednosti.</summary>
    public static SettingsApplyResult ResetAll(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Reset(settings.Catalog.Definitions);
    }
}
