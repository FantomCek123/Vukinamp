using VukinamP.Core.Loudness;

namespace VukinamP.Playback.Player;

/// <summary>
/// Merenje glasnoće jedne pesme za normalizaciju: rezultat (kad stigne) i prekid. Pripada pesmi koja se priprema, a
/// kad ona krene, pesmi koja svira; kad pesma ode (odbačena, zamenjena, zaustavljena), merenje se prekida.
/// </summary>
/// <remarks>Menja ga samo nit kontrolera; pozadinski posao koristi samo <see cref="Token"/>.</remarks>
internal sealed class LoudnessMeasurement : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();

    public LoudnessMeasurement()
    {
        Token = _cancellation.Token;
    }

    /// <summary>Token merenja; uzet unapred, jer se izvor tokena zatvara sa merenjem.</summary>
    public CancellationToken Token { get; }

    /// <summary>Izmerena glasnoća; null dok merenje ne završi, ili ako glasnoća ne može da se izmeri.</summary>
    public TrackLoudness? Result { get; set; }

    /// <summary>
    /// Pesma sa kojom se ova izjednačava (prethodna sa poznatom glasnoćom), uzeta kad je ova pripremljena; ostaje ista i
    /// kad se ispravka računa ponovo (promena podešavanja).
    /// </summary>
    public Normalization.LoudnessReference? Basis { get; private set; }

    public bool IsBasisSet { get; private set; }

    /// <summary>Izložilac ispravke (<see cref="Normalization.LoudnessMatcher"/>); 1 dok glasnoća nije poznata.</summary>
    public double Exponent { get; set; } = 1;

    /// <summary>Izložilac je izračunat iz poznate glasnoće (ne menja se kad se pomeri slajder).</summary>
    public bool HasExponent { get; set; }

    public void SetBasis(Normalization.LoudnessReference? basis)
    {
        Basis = basis;
        IsBasisSet = true;
    }

    /// <summary>Pesma je otišla: rezultat koji stigne kasnije se odbacuje.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Prekida merenje ako još traje.</summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        _cancellation.Cancel();
        _cancellation.Dispose();
    }
}
