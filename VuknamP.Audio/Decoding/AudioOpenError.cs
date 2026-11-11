namespace VuknamP.Audio.Decoding;

/// <summary>Zašto audio fajl nije mogao da se otvori; razlog ide u log, a pesma se preskače.</summary>
public enum AudioOpenError
{
    /// <summary>Fajl ili folder ne postoji (nestao ili premešten).</summary>
    FileNotFound,

    /// <summary>Format nije podržan, fajl nije audio ili nema audio zapis.</summary>
    UnsupportedFormat,

    /// <summary>Fajl postoji, ali ne može da se pročita (zaključan, bez prava pristupa, oštećen).</summary>
    Unreadable,
}
