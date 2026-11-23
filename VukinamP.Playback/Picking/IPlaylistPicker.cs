namespace VukinamP.Playback.Picking;

/// <summary>
/// Bira iz koje plejliste ide sledeća pesma. Implementacija nema stanje: krediti dolaze iz stanja sesije
/// i vraćaju se izmenjeni u rezultatu.
/// </summary>
public interface IPlaylistPicker
{
    /// <summary>
    /// Bira plejlistu među <paramref name="candidates"/> (po redosledu skupa).
    /// Ako nijedan kandidat nije dostupan, vraća rezultat vrste <see cref="PlaylistPickKind.None"/>.
    /// </summary>
    PlaylistPickResult Pick(IReadOnlyList<PlaylistCandidate> candidates, PlaylistCredits credits);
}
