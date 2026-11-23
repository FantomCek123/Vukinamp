namespace VukinamP.Core.Settings;

/// <summary>Opis podešavanja trajanja za UI (<see cref="SettingValueKind.Duration"/>).</summary>
public interface IDurationSetting : ISettingDefinition
{
    TimeSpan Min { get; }

    TimeSpan Max { get; }

    /// <summary>Korak kontrole u UI-ju; ne proverava se pri upisu.</summary>
    TimeSpan Increment { get; }
}
