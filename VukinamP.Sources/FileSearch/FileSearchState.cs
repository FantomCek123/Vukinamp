namespace VukinamP.Sources.FileSearch;

/// <summary>Da li izvor rezultata može da odgovara.</summary>
public enum FileSearchState
{
    Ready,

    /// <summary>Učitava se (sačuvan indeks, ili Everything čita svoju bazu); rezultata još nema.</summary>
    Loading,

    /// <summary>Sopstveni indeks čita diskove; rezultati su iz prethodnog indeksa ili rastu dok čitanje traje.</summary>
    Indexing,
}
