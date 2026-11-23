namespace VukinamP.Core.Settings;

/// <summary>Odakle su podešavanja učitana.</summary>
public enum SettingsLoadSource
{
    /// <summary>Glavni fajl.</summary>
    Main,

    /// <summary>Rezervna kopija prethodnog upisa (glavni fajl nedostaje ili je oštećen).</summary>
    Backup,

    /// <summary>Nema ispravnog fajla; sva podešavanja su podrazumevana.</summary>
    Initial,
}
