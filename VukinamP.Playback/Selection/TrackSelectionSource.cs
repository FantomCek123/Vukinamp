namespace VukinamP.Playback.Selection;

/// <summary>Odakle je pesma došla u izboru <see cref="NextTrackSelector"/>-a.</summary>
public enum TrackSelectionSource
{
    /// <summary>Nema pesme: plejer staje (ili, za Prev, nema ničeg pre trenutne pesme).</summary>
    None,

    /// <summary>Prva pesma iz queue-a.</summary>
    Queue,

    /// <summary>Next posle Prev: sledeća pesma iz istorije.</summary>
    HistoryForward,

    /// <summary>Prev: prethodna pesma iz istorije. Ako ne može da se pusti, kontroler nastavlja unazad.</summary>
    HistoryBack,

    /// <summary>Automatski izbor: plejlista deficit metodom, pesma po politici redosleda.</summary>
    Auto,

    /// <summary>Pesma koju je korisnik sam izabrao (dvoklik u plejlisti, prevlačenje u glavni prozor).</summary>
    Manual,
}
