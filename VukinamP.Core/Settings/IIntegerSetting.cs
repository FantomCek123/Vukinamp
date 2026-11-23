namespace VukinamP.Core.Settings;

/// <summary>Opis celobrojnog podešavanja za UI (<see cref="SettingValueKind.WholeNumber"/>).</summary>
public interface IIntegerSetting : ISettingDefinition
{
    int Min { get; }

    int Max { get; }

    /// <summary>Korak kontrole u UI-ju; ne proverava se pri upisu.</summary>
    int Increment { get; }

    /// <summary>Oznaka jedinice (npr. "tracks"); može biti <see langword="null"/>.</summary>
    string? Unit { get; }
}
