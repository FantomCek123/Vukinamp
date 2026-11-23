namespace VukinamP.Core.Importing;

/// <summary>Zašto izvor nije dao pesme.</summary>
public enum TrackImportProblem
{
    /// <summary>Izvor ne postoji (fajl ili folder obrisan, pogrešna putanja, YouTube video ili plejlista uklonjeni ili privatni).</summary>
    NotFound,

    /// <summary>Izvor postoji, ali ne može da se pročita (prava pristupa, greška diska, neočekivan odgovor).</summary>
    Unreadable,

    /// <summary>Nijedan uvoznik ne zna za izvor, ili fajl nije podržanog formata.</summary>
    Unsupported,

    /// <summary>Izvor trenutno nije dostupan (nema interneta, alat nije mogao da se preuzme); vredi pokušati kasnije.</summary>
    Unavailable,

    /// <summary>Izvor traži prijavu (YouTube: "potvrdi da nisi bot"); korisnik dobija poruku.</summary>
    SignInRequired,
}
