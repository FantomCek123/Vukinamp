using VukinamP.Core.Media;

namespace VukinamP.Core.Loudness;

/// <summary>
/// Meri glasnoću celog fajla: dekoduje ga do kraja, pa je sporo i troši procesor. Zove se samo u pozadini
/// (<see cref="ILoudnessProvider"/>), nikad na niti kontrolera ni UI-ja.
/// </summary>
public interface ILoudnessAnalyzer
{
    /// <param name="filePath">Puna putanja lokalnog fajla.</param>
    /// <param name="cancellationToken">Prekida merenje (proverava se posle svakog komada zvuka).</param>
    /// <exception cref="MediaOpenException">Fajl ne može da se otvori.</exception>
    /// <exception cref="OperationCanceledException">Merenje je prekinuto.</exception>
    TrackLoudness Analyze(string filePath, CancellationToken cancellationToken);
}
