using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>
/// Definicija jednog podešavanja: ključ, grupa, naziv, podrazumevana vrednost, pravila provere i JSON oblik.
/// Novo podešavanje je nova klasa definicije; UI ga prikazuje iz <see cref="SettingsCatalog"/> bez izmena.
/// </summary>
public interface ISettingDefinition
{
    /// <summary>
    /// Stabilan ključ u fajlu podešavanja (npr. <c>transition.duration</c>): segmenti od slova i cifara, počinju malim slovom,
    /// odvojeni tačkom. Ne menja se posle objavljivanja, jer bi korisnik izgubio vrednost.
    /// </summary>
    string Key { get; }

    SettingGroup Group { get; }

    /// <summary>Naziv za dijalog (engleski, kao sav tekst koji korisnik vidi).</summary>
    string DisplayName { get; }

    /// <summary>Objašnjenje ispod kontrole; može biti <see langword="null"/>.</summary>
    string? Description { get; }

    /// <summary>Redosled unutar grupe.</summary>
    int Order { get; }

    SettingValueKind Kind { get; }

    /// <summary>Tip vrednosti (isti kao <c>T</c> u <see cref="ISettingDefinition{T}"/>).</summary>
    Type ValueType { get; }

    object DefaultValue { get; }

    /// <summary>Proverava vrednost; pogrešan tip je neispravna vrednost.</summary>
    SettingValidation ValidateValue(object? value);

    /// <summary>
    /// Da li podešavanje ima uticaja uz vrednosti drugih podešavanja (npr. dužina crossfade-a uz Gapless nema).
    /// UI gasi kontrolu kad nema, a vrednost ostaje sačuvana. <paramref name="valueOf"/> daje vrednost podešavanja;
    /// dijalog može da prosledi i vrednosti koje još nisu primenjene.
    /// </summary>
    bool IsEnabled(Func<ISettingDefinition, object> valueOf);

    /// <summary>
    /// Čita vrednost iz JSON-a. Vraća <see langword="false"/> kad oblik ne odgovara (npr. tekst umesto broja).
    /// Ne proverava opseg; za to je <see cref="ValidateValue"/>.
    /// </summary>
    bool TryReadJson(JsonElement element, out object? value);

    /// <summary>Upisuje vrednost u JSON; vrednost mora biti ispravnog tipa.</summary>
    void WriteJson(Utf8JsonWriter writer, object value);
}
