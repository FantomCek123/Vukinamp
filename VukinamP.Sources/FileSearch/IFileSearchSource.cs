namespace VukinamP.Sources.FileSearch;

/// <summary>Izvor rezultata pretrage fajlova: Everything (preko IPC-a) ili sopstveni indeks diskova.</summary>
public interface IFileSearchSource
{
    /// <summary>
    /// Stavke od <paramref name="offset"/> (najviše <paramref name="count"/>) i ukupan broj pogodaka. Ista pretraga sa
    /// drugim <paramref name="offset"/>-om je brza (lista traži deo po deo dok se pomera).
    /// </summary>
    /// <exception cref="FileSearchUnavailableException">Izvor trenutno ne radi (npr. Everything je ugašen).</exception>
    Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken);
}
