namespace VukinamP.Playback.Transitions;

/// <summary>Pravi krivu za izabrani tip iz podešavanja.</summary>
public static class TransitionCurves
{
    public static ITransitionCurve Create(TransitionCurveKind kind) =>
        kind switch
        {
            TransitionCurveKind.Cosine => CosineTransitionCurve.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Nepoznat tip krive tranzicije."),
        };
}
