namespace VuknamP.Core.Importing;

/// <summary>Zašto izvor nije dao pesme.</summary>
public enum TrackImportProblem
{
    /// <summary>Izvor ne postoji (fajl ili folder obrisan, pogrešna putanja).</summary>
    NotFound,

    /// <summary>Izvor postoji, ali ne može da se pročita (prava pristupa, greška diska).</summary>
    Unreadable,

    /// <summary>Nijedan uvoznik ne zna za izvor, ili fajl nije podržanog formata.</summary>
    Unsupported,
}
