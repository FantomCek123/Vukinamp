using NAudio.MediaFoundation;
using NAudio.Wave;

namespace VukinamP.Tests.Audio;

/// <summary>Pravi kratke test fajlove (sinus, stereo, 16 bita, 44,1 kHz) u svim formatima koje plejer podržava.</summary>
internal static class AudioTestFiles
{
    public const int SampleRate = FlacTestWriter.SampleRate;
    public const int Channels = 2;

    /// <summary>
    /// Trajanje test signala. Windows FLAC izvor za fajlove kraće od oko pola sekunde prijavljuje trajanje 0
    /// (dekodovanje i dalje radi), pa signal nije kraći od 1 s.
    /// </summary>
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(1);

    private const double Amplitude = 0.5;
    private const double LeftFrequency = 440;
    private const double RightFrequency = 660;
    private const int Mp3BitRate = 192_000;
    private const int AacBitRate = 192_000;
    private const int WmaBitRate = 128_000;

    /// <summary>Isti signal kao u fajlovima, kanali naizmenično.</summary>
    public static short[] CreateSignal()
    {
        var frames = (int)(SampleRate * Duration.TotalSeconds);
        var samples = new short[frames * Channels];

        for (var i = 0; i < frames; i++)
        {
            var time = (double)i / SampleRate;
            samples[i * Channels] = ToPcm(Math.Sin(2 * Math.PI * LeftFrequency * time));
            samples[(i * Channels) + 1] = ToPcm(Math.Sin(2 * Math.PI * RightFrequency * time));
        }

        return samples;
    }

    public static void WriteWav(string path)
    {
        var samples = CreateSignal();
        using var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, Channels));
        writer.WriteSamples(samples, 0, samples.Length);
    }

    public static void WriteFlac(string path) => FlacTestWriter.Write(path, CreateSignal(), Channels);

    /// <summary>MP3 preko Media Foundation enkodera (ugrađen u Windows 8 i novije).</summary>
    public static void WriteMp3(string path, string workDirectory) =>
        EncodeFromWav(path, workDirectory, (reader, output) => MediaFoundationEncoder.EncodeToMp3(reader, output, Mp3BitRate));

    /// <summary>AAC u MP4 kontejneru (isti format za .m4a i .mp4).</summary>
    public static void WriteAac(string path, string workDirectory) =>
        EncodeFromWav(path, workDirectory, (reader, output) => MediaFoundationEncoder.EncodeToAac(reader, output, AacBitRate));

    /// <summary>WMA (Windows Media Audio u ASF kontejneru) preko Media Foundation enkodera.</summary>
    public static void WriteWma(string path, string workDirectory) =>
        EncodeFromWav(path, workDirectory, (reader, output) => MediaFoundationEncoder.EncodeToWma(reader, output, WmaBitRate));

    /// <summary>Fajl sa nasumičnim bajtovima (nije audio), sa zadatom ekstenzijom.</summary>
    public static void WriteGarbage(string path, int length)
    {
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        File.WriteAllBytes(path, bytes);
    }

    private static short ToPcm(double value) => (short)Math.Round(value * Amplitude * short.MaxValue);

    private static void EncodeFromWav(string path, string workDirectory, Action<IWaveProvider, string> encode)
    {
        MediaFoundationApi.Startup();

        var wavPath = Path.Combine(workDirectory, Guid.NewGuid().ToString("N") + ".wav");
        WriteWav(wavPath);

        // Enkoder bira kontejner po ekstenziji, pa se piše u .mp4/.mp3 i tek onda preimenuje.
        var extension = Path.GetExtension(path);
        var encodedPath = Path.ChangeExtension(wavPath, extension is ".mp3" or ".wma" ? extension : ".mp4");
        using (var reader = new WaveFileReader(wavPath))
        {
            encode(reader, encodedPath);
        }

        File.Move(encodedPath, path, overwrite: true);
        File.Delete(wavPath);
    }
}
