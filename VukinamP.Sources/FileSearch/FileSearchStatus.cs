namespace VukinamP.Sources.FileSearch;

/// <summary>Stanje pretrage za statusnu traku prozora.</summary>
/// <param name="Backend">Odakle stižu rezultati.</param>
/// <param name="State">Da li izvor može da odgovara.</param>
/// <param name="IndexedCount">Koliko je stavki pročitano dok se indeksira, inače koliko ih ima indeks (0 za Everything).</param>
/// <param name="Version">Menja se kad rezultati iste pretrage mogu biti drugačiji (nov indeks, drugi izvor, osvežavanje).</param>
public sealed record FileSearchStatus(FileSearchBackend Backend, FileSearchState State, int IndexedCount, long Version);
