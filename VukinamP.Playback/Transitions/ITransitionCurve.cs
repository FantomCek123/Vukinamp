namespace VukinamP.Playback.Transitions;

/// <summary>
/// Težine plejlisti u funkciji vremena tranzicije. Implementacija je čista funkcija, bez stanja:
/// sat, pauza i ostalo stanje su u sesiji, a kriva samo preslikava vreme u težine.
/// </summary>
public interface ITransitionCurve
{
    /// <summary>
    /// Težina svake plejliste (po redosledu skupa) u trenutku <paramref name="elapsed"/>.
    /// Težine su u [0, 1] i zbiru daju 1; za 0 plejlisti vraća praznu listu.
    /// Vreme pre početka se tretira kao početak, a posle <paramref name="duration"/> ostaje poslednja plejlista na 100%.
    /// </summary>
    IReadOnlyList<double> GetWeights(TimeSpan elapsed, TimeSpan duration, int playlistCount, TransitionCurveOptions options);

    /// <summary>
    /// Trenutak u kome plejlista <paramref name="playlistIndex"/> ima vrh (koristi se za skok na sledeću plejlistu i za grafikon).
    /// </summary>
    TimeSpan GetPeakTime(int playlistIndex, TimeSpan duration, int playlistCount);
}
