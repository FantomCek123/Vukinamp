namespace VukinamP.Core.Media;

/// <summary>Zašto pesma nije mogla da se otvori za puštanje; razlog ide u log, a pesma se preskače.</summary>
public enum MediaOpenError
{
    /// <summary>Fajl ili folder ne postoji (nestao ili premešten).</summary>
    NotFound,

    /// <summary>Format nije podržan, fajl nije audio ili nema audio zapis.</summary>
    UnsupportedFormat,

    /// <summary>Izvor postoji, ali ne može da se pročita (zaključan, bez prava pristupa, oštećen).</summary>
    Unreadable,

    /// <summary>Izvor trenutno nije dostupan (nema interneta, nema izvora za tu vrstu pesme).</summary>
    Unavailable,
}
