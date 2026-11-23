namespace VukinamP.Core.Settings;

/// <summary>Jedna promenjena vrednost: staro i novo stanje podešavanja.</summary>
public sealed record SettingChange(ISettingDefinition Definition, object OldValue, object NewValue);
