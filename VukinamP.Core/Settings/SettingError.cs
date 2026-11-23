namespace VukinamP.Core.Settings;

/// <summary>Neispravna vrednost jednog podešavanja, sa porukom za korisnika.</summary>
public sealed record SettingError(ISettingDefinition Definition, string Message);
