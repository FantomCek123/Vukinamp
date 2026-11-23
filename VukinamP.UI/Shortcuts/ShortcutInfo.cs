namespace VukinamP.UI.Shortcuts;

/// <summary>
/// Jedna prečica ili radnja mišem: taster (<see cref="Keys.None"/> za miš), tekst za prikaz, naziv, kratko objašnjenje,
/// gde radi i šta pokreće.
/// </summary>
public sealed record ShortcutInfo(Keys Keys, string KeyText, string Name, string Description, ShortcutScope Scope, ShortcutAction Action);
