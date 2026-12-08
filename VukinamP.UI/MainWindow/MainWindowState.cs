using VukinamP.Playback.Player;
using VukinamP.UI.Visualization;

namespace VukinamP.UI.MainWindow;

/// <summary>
/// Sve što glavni prozor prikazuje u jednom trenutku: izvedeno iz snimka plejera i iz stanja miša. Nepromenljivo,
/// sa jednakošću po vrednosti, pa prozor crta ponovo samo kad se nešto zaista promenilo.
/// </summary>
public sealed record MainWindowState
{
    public PlayerStatus Status { get; init; } = PlayerStatus.Stopped;

    /// <summary>Vreme na LCD-u; null znači prazan LCD (ništa ne svira, ili treptanje u pauzi).</summary>
    public LcdTimeText? Time { get; init; }

    /// <summary>Tekst natpisa: naziv pesme sa trajanjem, ili vrednost slajdera dok se vuče.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Pomak pokretnog natpisa ulevo, u pikselima skina.</summary>
    public int TitleOffset { get; init; }

    /// <summary>
    /// Uvećanje slova natpisa u odnosu na font skina: u normalnoj veličini veće od 1, da slova ne budu mnogo sitnija
    /// nego na Double size.
    /// </summary>
    public float TitleScale { get; init; } = 1f;

    /// <summary>Displej tranzicije, levo: plejliste koje se čuju i njihov udeo ("Rock 60% / Jazz 40%").</summary>
    public string TransitionWeights { get; init; } = string.Empty;

    /// <summary>Displej tranzicije, desno: sat tranzicije ("23/60 min").</summary>
    public string TransitionClock { get; init; } = string.Empty;

    /// <summary>Tranzicija je ručno pauzirana (displej je prigušen).</summary>
    public bool TransitionPaused { get; init; }

    /// <summary>Položaj klizača glasnoće (0–1).</summary>
    public double VolumeFraction { get; init; } = 1;

    /// <summary>Položaj klizača balansa (0 levo, 0,5 sredina, 1 desno).</summary>
    public double BalanceFraction { get; init; } = 0.5;

    /// <summary>Položaj u pesmi (0–1); null kad premotavanje nije moguće (traka bez klizača).</summary>
    public double? PositionFraction { get; init; }

    public bool Shuffle { get; init; }

    public bool Repeat { get; init; }

    /// <summary>Prozor plejliste je otvoren (dugme "PL" je upaljeno).</summary>
    public bool PlaylistVisible { get; init; }

    /// <summary>Zvuk je utišan (dugme "MUTE" je upaljeno).</summary>
    public bool Muted { get; init; }

    /// <summary>Deo koji je pritisnut mišem i prikazuje se pritisnut.</summary>
    public MainWindowPart PressedPart { get; init; }

    /// <summary>Prozor je aktivan (naslovna traka se crta jače).</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>Sličica displeja vizuelizacije; null kad je vizuelizacija isključena.</summary>
    public VisualizationFrame? Visualization { get; init; }
}
