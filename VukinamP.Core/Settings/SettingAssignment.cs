namespace VukinamP.Core.Settings;

/// <summary>Zahtev da se podešavanje postavi na vrednost; više njih se primenjuje zajedno (<see cref="ISettings.Apply"/>).</summary>
public sealed record SettingAssignment
{
    public SettingAssignment(ISettingDefinition definition, object value)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(value);

        Definition = definition;
        Value = value;
    }

    public ISettingDefinition Definition { get; }

    public object Value { get; }

    public static SettingAssignment Create<T>(ISettingDefinition<T> definition, T value)
        where T : notnull =>
        new(definition, value);

    /// <summary>Vraća podešavanje na podrazumevanu vrednost.</summary>
    public static SettingAssignment ToDefault(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new SettingAssignment(definition, definition.DefaultValue);
    }
}
