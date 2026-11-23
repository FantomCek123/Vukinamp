using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Neprimenjene izmene dijaloga podešavanja: vrednost svakog podešavanja iz kataloga kakva je u dijalogu.
/// Ne zavisi od WinForms-a, pa se testira bez prozora.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Apply"/> šalje samo izmenjene vrednosti, zajedno (sve ili ništa, kao <see cref="ISettings.Apply"/>).
/// Da li podešavanje ima uticaja (<see cref="IsEnabled"/>) računa se iz vrednosti u dijalogu, pa npr. dužina
/// crossfade-a postane aktivna čim se izabere Crossfade, pre primene.
/// </para>
/// <para>
/// Promena spolja dok je dijalog otvoren (npr. "Show queue" iz menija plejliste) se prenosi u dijalog samo za
/// podešavanja koja korisnik u dijalogu nije menjao (<see cref="Sync"/>); njegova izmena ima prednost.
/// </para>
/// </remarks>
public sealed class SettingsEditSession
{
    private readonly ISettings _settings;
    private readonly Dictionary<string, object> _pending = new(StringComparer.Ordinal);

    // Vrednost iz podešavanja kad je dijalog poslednji put usklađen; po njoj se zna da li je korisnik menjao vrednost.
    private readonly Dictionary<string, object> _baseline = new(StringComparer.Ordinal);

    public SettingsEditSession(ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        Revert();
    }

    public SettingsCatalog Catalog => _settings.Catalog;

    /// <summary>Da li se bar jedna vrednost u dijalogu razlikuje od trenutne.</summary>
    public bool HasChanges => Catalog.Definitions.Any(IsModified);

    /// <summary>Vrednost u dijalogu (izmenjena ili trenutna).</summary>
    public object GetValue(ISettingDefinition definition) => _pending[KeyOf(definition)];

    /// <summary>Menja vrednost u dijalogu; ne proverava je (to radi <see cref="Validate"/>) i ne primenjuje je.</summary>
    public void SetValue(ISettingDefinition definition, object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _pending[KeyOf(definition)] = value;
    }

    /// <summary>Da li se vrednost u dijalogu razlikuje od trenutne vrednosti podešavanja.</summary>
    public bool IsModified(ISettingDefinition definition) =>
        !Equals(_pending[KeyOf(definition)], _settings.GetValueObject(definition));

    /// <summary>Da li je vrednost u dijalogu podrazumevana.</summary>
    public bool IsDefault(ISettingDefinition definition) =>
        Equals(_pending[KeyOf(definition)], definition.DefaultValue);

    /// <summary>Da li podešavanje ima uticaja uz vrednosti iz dijaloga (i neprimenjene).</summary>
    public bool IsEnabled(ISettingDefinition definition)
    {
        KeyOf(definition);
        return definition.IsEnabled(GetValue);
    }

    public SettingValidation Validate(ISettingDefinition definition) =>
        definition.ValidateValue(_pending[KeyOf(definition)]);

    /// <summary>Vraća vrednosti u dijalogu na podrazumevane (npr. "Defaults" za jednu stranu); ne primenjuje ih.</summary>
    public void ResetToDefaults(IEnumerable<ISettingDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        foreach (var definition in definitions)
        {
            _pending[KeyOf(definition)] = definition.DefaultValue;
        }
    }

    /// <summary>Odbacuje sve izmene: dijalog ponovo pokazuje trenutne vrednosti.</summary>
    public void Revert()
    {
        _pending.Clear();
        _baseline.Clear();
        foreach (var definition in Catalog.Definitions)
        {
            var current = _settings.GetValueObject(definition);
            _pending[definition.Key] = current;
            _baseline[definition.Key] = current;
        }
    }

    /// <summary>
    /// Prenosi promene napravljene spolja: podešavanje koje korisnik u dijalogu nije menjao dobija novu vrednost,
    /// a izmenjeno ostaje kakvo ga je korisnik ostavio. Vraća da li se neka vrednost u dijalogu promenila.
    /// </summary>
    public bool Sync()
    {
        var changed = false;
        foreach (var definition in Catalog.Definitions)
        {
            var current = _settings.GetValueObject(definition);
            var baseline = _baseline[definition.Key];
            if (Equals(current, baseline))
            {
                continue;
            }

            if (Equals(_pending[definition.Key], baseline))
            {
                _pending[definition.Key] = current;
                changed = true;
            }

            _baseline[definition.Key] = current;
        }

        return changed;
    }

    /// <summary>
    /// Primenjuje izmenjene vrednosti zajedno. Ako je neka neispravna, ne primenjuje se nijedna, a izmene ostaju
    /// u dijalogu; greške su u rezultatu.
    /// </summary>
    public SettingsApplyResult Apply()
    {
        var assignments = Catalog.Definitions
            .Where(IsModified)
            .Select(definition => new SettingAssignment(definition, _pending[definition.Key]))
            .ToList();

        if (assignments.Count == 0)
        {
            return SettingsApplyResult.Success;
        }

        var result = _settings.Apply(assignments);
        if (result.Succeeded)
        {
            Sync();
        }

        return result;
    }

    private string KeyOf(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (!_pending.ContainsKey(definition.Key))
        {
            throw new ArgumentException($"Podešavanje '{definition.Key}' nije u katalogu.", nameof(definition));
        }

        return definition.Key;
    }
}
