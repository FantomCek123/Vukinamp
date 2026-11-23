namespace VukinamP.Sources.FileSearch;

/// <summary>Odakle stižu rezultati pretrage.</summary>
public enum FileSearchBackend
{
    /// <summary>Program Everything (voidtools), kad radi.</summary>
    Everything,

    /// <summary>Sopstveni indeks diskova.</summary>
    BuiltInIndex,
}
