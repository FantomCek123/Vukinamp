using VuknamP.Core.Media;

namespace VuknamP.Core.Loudness;

/// <summary>
/// Glasnoća pesme za normalizaciju: iz keša odmah, a inače se meri u pozadini (fajl se dekoduje ceo).
/// Metode su bezbedne sa bilo koje niti.
/// </summary>
public interface ILoudnessProvider
{
    /// <summary>
    /// Glasnoća fajla. Ako je isti fajl (putanja, veličina, vreme izmene) već izmeren, zadatak je odmah završen; inače se
    /// završava kad merenje u pozadini završi. Null znači da glasnoća ne može da se izmeri (fajl ne postoji ili ne može da
    /// se dekoduje); razlog ide u log. Isti fajl se ne meri dvaput istovremeno, a merenje staje kad ga više niko ne čeka.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> je otkazan.</exception>
    Task<TrackLoudness?> GetLoudnessAsync(PlayableMedia media, CancellationToken cancellationToken = default);

    /// <summary>
    /// Meri fajlove unapred, u pozadini, kad nema drugih merenja (pesme iz plejlisti), da glasnoća bude poznata čim
    /// pesma krene. Već izmereni i već zatraženi fajlovi se preskaču; pravi zahtev (<see cref="GetLoudnessAsync"/>) uvek
    /// ima prednost. Podrazumevano ne radi ništa.
    /// </summary>
    void Prefetch(IReadOnlyList<string> filePaths)
    {
    }
}
