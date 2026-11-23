namespace VukinamP.Sources.FileSearch;

/// <summary>Pretraga fajlova kako je vidi prozor "Search": izvor rezultata, stanje i životni ciklus prozora.</summary>
public interface IFileSearchProvider : IFileSearchSource
{
    /// <summary>Stanje za statusnu traku; prozor ga čita tajmerom i ponavlja pretragu kad se promeni verzija.</summary>
    FileSearchStatus GetStatus();

    /// <summary>Prozor je otvoren (sopstveni indeks se učitava ako Everything ne radi).</summary>
    void Activate();

    /// <summary>Prozor je zatvoren (sopstveni indeks se posle nekog vremena oslobađa).</summary>
    void Deactivate();

    /// <summary>
    /// Prozor je ponovo u fokusu ili je pritisnut F5: rezultati se osvežavaju (sopstveni indeks se čita ponovo ako je
    /// stariji od <paramref name="maxAge"/>).
    /// </summary>
    void Refresh(TimeSpan maxAge);

    /// <summary>Sledeća pretraga ne koristi zapamćene rezultate (prozor je spreman za nove).</summary>
    void InvalidateResults();
}
