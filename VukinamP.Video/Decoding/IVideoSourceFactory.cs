namespace VukinamP.Video.Decoding;

/// <summary>Otvara sliku iz lokalnog fajla (u testovima i bez Media Foundation-a).</summary>
public interface IVideoSourceFactory
{
    /// <summary>
    /// Otvara video zapis fajla; <see langword="null"/> kad fajl nema sliku (samo zvuk). Sporo (desetine ms, sa
    /// hardverskim dekodovanjem i više), pa se zove van UI niti.
    /// </summary>
    /// <exception cref="VideoOpenException">Fajl ne postoji ili slika ne može da se dekoduje.</exception>
    IVideoFrameSource? TryOpen(string path, VideoSourceOptions options);
}
