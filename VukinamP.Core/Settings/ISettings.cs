namespace VukinamP.Core.Settings;

/// <summary>
/// Trenutne vrednosti podešavanja. Čitanje je bezbedno sa bilo koje niti. Promena važi odmah, bez restarta:
/// komponente čitaju vrednost pri svakom korišćenju ili slušaju <see cref="Changed"/>.
/// </summary>
public interface ISettings
{
    /// <summary>Sva poznata podešavanja; iz nje UI gradi dijalog.</summary>
    SettingsCatalog Catalog { get; }

    /// <summary>
    /// Obaveštava o promenjenim vrednostima. Poziva se sinhrono, na niti koja je promenu napravila,
    /// pa UI sam prelazi na UI nit. Izuzetak jednog slušaoca ne sprečava ostale.
    /// </summary>
    event EventHandler<SettingsChangedEventArgs>? Changed;

    /// <summary>Vrednost podešavanja; za podešavanje koje nije u <see cref="Catalog"/> baca izuzetak.</summary>
    T GetValue<T>(ISettingDefinition<T> definition)
        where T : notnull;

    /// <summary>Isto što i <see cref="GetValue{T}"/>, za kod koji radi sa definicijama bez tipa (UI).</summary>
    object GetValueObject(ISettingDefinition definition);

    /// <summary>
    /// Proverava i primenjuje vrednosti zajedno: ili sve ili ništa, uz jedno obaveštenje.
    /// Vrednost jednaka trenutnoj nije promena. Neispravna vrednost nije izuzetak nego deo rezultata.
    /// </summary>
    SettingsApplyResult Apply(IEnumerable<SettingAssignment> assignments);
}
