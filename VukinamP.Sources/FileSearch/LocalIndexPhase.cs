namespace VukinamP.Sources.FileSearch;

/// <summary>Šta sopstveni indeks trenutno radi.</summary>
public enum LocalIndexPhase
{
    /// <summary>Miruje (indeks je spreman ili nije učitan).</summary>
    Idle,

    /// <summary>Čita sačuvan indeks sa diska.</summary>
    Loading,

    /// <summary>Čita diskove (rezultati su iz prethodnog indeksa ili rastu dok čitanje traje).</summary>
    Scanning,
}
