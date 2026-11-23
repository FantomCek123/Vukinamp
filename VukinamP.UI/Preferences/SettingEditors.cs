using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Bira editor po vrsti podešavanja (<see cref="SettingValueKind"/>) i opisu za UI (<see cref="IIntegerSetting"/>,
/// <see cref="IDurationSetting"/>, <see cref="IChoiceSetting"/>). Nova vrsta je jedan nov unos ovde; vrsta bez
/// editora se prikazuje samo za čitanje.
/// </summary>
public static class SettingEditors
{
    private static readonly Dictionary<SettingValueKind, Func<ISettingDefinition, ISettingEditor?>> Factories = new()
    {
        [SettingValueKind.Boolean] = definition => definition.ValueType == typeof(bool) ? new BooleanSettingEditor(definition) : null,
        [SettingValueKind.WholeNumber] = definition => definition is IIntegerSetting setting ? new IntegerSettingEditor(setting) : null,
        [SettingValueKind.Duration] = definition => definition is IDurationSetting setting ? new DurationSettingEditor(setting) : null,
        [SettingValueKind.Choice] = definition => definition is IChoiceSetting setting ? new ChoiceSettingEditor(setting) : null,
        [SettingValueKind.DynamicChoice] = definition => definition is IDynamicChoiceSetting setting ? new DynamicChoiceSettingEditor(setting) : null,
        [SettingValueKind.FolderList] = definition => definition.ValueType == typeof(FolderList) ? new FolderListSettingEditor(definition) : null,
    };

    public static ISettingEditor Create(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return Factories.TryGetValue(definition.Kind, out var factory) && factory(definition) is { } editor
            ? editor
            : new ReadOnlySettingEditor(definition);
    }
}
