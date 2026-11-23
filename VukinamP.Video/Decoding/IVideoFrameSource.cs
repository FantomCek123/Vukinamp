using VukinamP.Video.Frames;

namespace VukinamP.Video.Decoding;

/// <summary>
/// Izvor slika jednog video fajla (Media Foundation; u testovima lažni). Koristi ga samo jedna nit u isto vreme
/// (dekoder nit iz <see cref="Playback.VideoDecoder"/>).
/// </summary>
public interface IVideoFrameSource : IDisposable
{
    VideoStreamInfo Info { get; }

    /// <summary>
    /// Dekoduje sledeću sliku. Slika koja se završava do <paramref name="discardBefore"/> već kasni: ne kopira se
    /// (<see cref="VideoReadStatus.Skipped"/>), da dekoder posle premotavanja ili zastoja brže stigne zvuk.
    /// </summary>
    /// <param name="discardBefore">Slike koje se završavaju do ovog vremena se preskaču.</param>
    /// <param name="pool">Odakle se uzima niz piksela za kopiranu sliku.</param>
    VideoReadResult ReadFrame(TimeSpan discardBefore, VideoFramePool pool);

    /// <summary>
    /// Premotava na <paramref name="position"/>. Sledeće čitanje kreće od ključne slike pre te pozicije, pa slike do nje
    /// treba preskočiti (<see cref="ReadFrame"/> sa istim vremenom).
    /// </summary>
    void Seek(TimeSpan position);
}
