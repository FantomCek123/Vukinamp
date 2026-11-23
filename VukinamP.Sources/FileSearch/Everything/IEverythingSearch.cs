namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>Pretraga preko programa Everything (iza interfejsa zbog testova).</summary>
public interface IEverythingSearch : IFileSearchSource
{
    /// <summary>Da li Everything radi i ima učitanu bazu. Brzo (jedna poruka, najviše pola sekunde).</summary>
    EverythingState GetState();
}
