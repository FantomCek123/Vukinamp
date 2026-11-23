using VukinamP.Core.Engine;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Selection;

namespace VukinamP.Playback.Player;

/// <summary>
/// Pesma koja se priprema u pozadini: učitavanje unapred (oko 15 s pre prelaza na nju) ili pesma koja treba da krene
/// čim bude spremna (Next, Prev, ručni izbor, kraj pesme). Stanje izbora se upisuje tek kad pesma krene
/// (<see cref="CommitState"/>) ili ne uspe (<see cref="FailureState"/>), pa se odbačena priprema ne vidi.
/// </summary>
/// <remarks>Menja ga samo nit kontrolera; pozadinski posao čita samo nepromenljive podatke i tokene.</remarks>
internal sealed class StartRequest : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private bool _ownsLoudness = true;

    public StartRequest(
        Track track,
        TrackSelectionState? commitState,
        TrackSelectionState? failureState,
        TimeSpan startPosition,
        StartDirection direction,
        long baseVersion,
        bool playWhenReady)
    {
        Track = track;
        CommitState = commitState;
        FailureState = failureState;
        StartPosition = startPosition;
        Direction = direction;
        BaseVersion = baseVersion;
        PlayWhenReady = playWhenReady;
        Token = _cancellation.Token;
    }

    public Track Track { get; }

    /// <summary>Stanje izbora koje se upisuje kad pesma krene; null znači da se stanje ne menja (nastavak iste pesme).</summary>
    public TrackSelectionState? CommitState { get; set; }

    /// <summary>Stanje izbora koje se upisuje kad pesma ne uspe; null znači da se stanje ne menja.</summary>
    public TrackSelectionState? FailureState { get; set; }

    public TimeSpan StartPosition { get; }

    /// <summary>Za automatski izbor: isti izbor kao plan, ako korisnik pre nego što krene doda pesme u queue.</summary>
    public PlannedTrack? Plan { get; init; }

    public StartDirection Direction { get; }

    /// <summary>Verzija ulaza izbora u trenutku izbora; učitavanje unapred važi samo dok se ona ne promeni.</summary>
    public long BaseVersion { get; }

    /// <summary>False za učitavanje unapred; true kad pesma treba da krene čim bude spremna.</summary>
    public bool PlayWhenReady { get; set; }

    /// <summary>
    /// Učitana pesma je zakazana u engine-u posle trenutne i kreće sama (gapless ili crossfade). Pre odbacivanja se
    /// otkazuje u engine-u; ako je prelaz već počeo, preuzima se.
    /// </summary>
    public bool IsScheduled { get; set; }

    /// <summary>Token pozadinske pripreme; uzet unapred, jer se izvor tokena zatvara sa zahtevom.</summary>
    public CancellationToken Token { get; }

    /// <summary>
    /// Merenje glasnoće ove pesme (normalizacija). Kad pesma krene, prelazi na nju (<see cref="DetachLoudness"/>);
    /// inače se prekida sa zahtevom.
    /// </summary>
    public LoudnessMeasurement Loudness { get; } = new();

    /// <summary>Pripremljena pesma u engine-u (dok ne krene ili se ne odbaci).</summary>
    public IEngineTrack? EngineTrack { get; set; }

    /// <summary>Zašto priprema nije uspela.</summary>
    public Exception? Failure { get; set; }

    public bool IsReady => EngineTrack is not null;

    public bool IsFailed => Failure is not null;

    /// <summary>Prekida pripremu i zatvara pripremljenu pesmu.</summary>
    public void Cancel()
    {
        _cancellation.Cancel();
        EngineTrack?.Dispose();
        EngineTrack = null;
    }

    /// <summary>Predaje merenje glasnoće pesmi koja kreće; zahtev ga posle toga ne prekida.</summary>
    public LoudnessMeasurement DetachLoudness()
    {
        _ownsLoudness = false;
        return Loudness;
    }

    public void Dispose()
    {
        _cancellation.Dispose();
        if (_ownsLoudness)
        {
            Loudness.Dispose();
        }
    }
}
