using NAudio.Wave;
using VukinamP.Audio.Conversion;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Formats;
using VukinamP.Core.Loudness;

namespace VukinamP.Audio.Loudness;

/// <summary>
/// Meri glasnoću lokalnog fajla (<see cref="LoudnessMeter"/>): dekoduje ga ceo preko <see cref="LocalAudioFileOpener"/>
/// (Media Foundation, a za formate koje Windows ne ume FFmpeg).
/// Meri se stereo zvuk kakav se pušta (mono se udvaja, višekanalni se miksuje u stereo, kao u deck-u), u izvornoj
/// frekvenciji fajla, jer glasnoća od nje ne zavisi.
/// </summary>
/// <remarks>
/// Radi na niti pozivaoca, koja mora da bude MTA (Media Foundation). Brzina zavisi od dekodera: MP3 od pet minuta je
/// na običnom računaru gotov za nekoliko sekundi. Memorija: jedan bafer od 64 KB i energije blokova merača.
/// </remarks>
public sealed class LoudnessAnalyzer : ILoudnessAnalyzer
{
    // Koliko okvira se dekoduje odjednom: niz od 64 KB, ispod granice za veliki heap, a prekid se proverava često.
    private const int ChunkFrames = 8_192;

    private readonly LocalAudioFileOpener _opener;

    /// <param name="opener">Otvaranje fajla, isto kao za puštanje.</param>
    public LoudnessAnalyzer(LocalAudioFileOpener opener)
    {
        ArgumentNullException.ThrowIfNull(opener);
        _opener = opener;
    }

    /// <summary>Samo Media Foundation (testovi).</summary>
    public static LoudnessAnalyzer Instance { get; } = new(LocalAudioFileOpener.MediaFoundationOnly);

    /// <exception cref="AudioFileOpenException">Fajl ne može da se otvori.</exception>
    /// <exception cref="OperationCanceledException">Merenje je prekinuto.</exception>
    public TrackLoudness Analyze(string filePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        using var source = _opener.Open(filePath);
        return Analyze(source, cancellationToken);
    }

    /// <summary>Meri već otvoren izvor (PCM ili IEEE float, bilo koji broj kanala) od trenutne pozicije do kraja.</summary>
    public static TrackLoudness Analyze(WaveStream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        var chain = source.ToSampleProvider();
        if (chain.WaveFormat.Channels != MixFormat.Channels)
        {
            chain = new StereoChannelMixer(chain);
        }

        var meter = new LoudnessMeter(chain.WaveFormat.SampleRate, MixFormat.Channels);
        var buffer = new float[ChunkFrames * MixFormat.Channels];

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var read = chain.Read(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                break;
            }

            meter.Process(buffer.AsSpan(0, read - (read % MixFormat.Channels)));
        }

        return meter.GetResult();
    }
}
