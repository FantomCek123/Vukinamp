namespace VukinamP.Playback.Transitions;

/// <summary>
/// Tip krive tranzicije koji korisnik bira u podešavanjima. Nova kriva dodaje vrednost ovde i granu u
/// <see cref="TransitionCurves.Create"/>; ostatak koda radi samo sa <see cref="ITransitionCurve"/>.
/// </summary>
public enum TransitionCurveKind
{
    /// <summary>Vrhovi ravnomerno raspoređeni, glatki (kosinus) prelaz između susednih (<see cref="CosineTransitionCurve"/>).</summary>
    Cosine,
}
