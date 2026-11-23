namespace VukinamP.Playback.Session;

/// <summary>Odakle je učitano stanje sesije.</summary>
public enum SessionLoadSource
{
    /// <summary>Nema zapamćene sesije (prvo pokretanje), ili ni glavni fajl ni rezervna kopija ne mogu da se pročitaju.</summary>
    Initial,

    /// <summary>Glavni fajl sesije.</summary>
    Main,

    /// <summary>Glavni fajl nedostaje ili je oštećen, pa je uzeta rezervna kopija (prethodni uspešan upis).</summary>
    Backup,
}
