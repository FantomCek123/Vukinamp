using System.Text;

namespace VukinamP.Tests.Video;

/// <summary>
/// Pravi mali AVI fajl bez enkodera (RIFF ručno): nekompresovane slike 24 bita (svaka jednobojna, svetlina po rednom
/// broju kao u <see cref="SyntheticVideoWriter"/>) i PCM zvuk iz <see cref="Audio.AudioTestFiles"/>, sa indeksom
/// (<c>idx1</c>), kao stari AVI fajlovi.
/// </summary>
internal static class AviTestWriter
{
    public const int Width = 32;
    public const int Height = 16;
    public const int FramesPerSecond = 10;

    private const int BytesPerPixel = 3;
    private const int Channels = Audio.AudioTestFiles.Channels;
    private const int SampleRate = Audio.AudioTestFiles.SampleRate;
    private const int BytesPerSample = 2;
    private const int BlockAlign = Channels * BytesPerSample;
    private const int AviHasIndex = 0x10;
    private const int KeyFrame = 0x10;
    private const int MainHeaderSize = 56;
    private const int StreamHeaderSize = 56;
    private const int BitmapHeaderSize = 40;
    private const int WaveFormatSize = 18;

    /// <summary>Upisuje AVI sa sekundom slike (10 slika) i istom sekundom zvuka.</summary>
    public static void Write(string path)
    {
        var signal = Audio.AudioTestFiles.CreateSignal();
        var frameCount = (int)(FramesPerSecond * Audio.AudioTestFiles.Duration.TotalSeconds);
        var frameBytes = Width * Height * BytesPerPixel;
        var audioPerFrame = signal.Length / Channels / frameCount;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);

        var riff = BeginChunk(writer, "RIFF", "AVI ");
        var headers = BeginChunk(writer, "LIST", "hdrl");

        WriteChunkHeader(writer, "avih", MainHeaderSize);
        writer.Write(1_000_000 / FramesPerSecond);
        writer.Write((frameBytes * FramesPerSecond) + (SampleRate * BlockAlign));
        writer.Write(0);
        writer.Write(AviHasIndex);
        writer.Write(frameCount);
        writer.Write(0);
        writer.Write(2);
        writer.Write(frameBytes);
        writer.Write(Width);
        writer.Write(Height);
        writer.Write(new byte[16]);

        var videoList = BeginChunk(writer, "LIST", "strl");
        WriteStreamHeader(writer, "vids", "DIB ", scale: 1, rate: FramesPerSecond, length: frameCount, bufferSize: frameBytes, sampleSize: 0);
        WriteChunkHeader(writer, "strf", BitmapHeaderSize);
        writer.Write(BitmapHeaderSize);
        writer.Write(Width);
        writer.Write(Height);
        writer.Write((short)1);
        writer.Write((short)(BytesPerPixel * 8));
        writer.Write(0);
        writer.Write(frameBytes);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        EndChunk(writer, videoList);

        var audioList = BeginChunk(writer, "LIST", "strl");
        WriteStreamHeader(writer, "auds", "\0\0\0\0", scale: BlockAlign, rate: SampleRate * BlockAlign, length: signal.Length / Channels, bufferSize: audioPerFrame * BlockAlign, sampleSize: BlockAlign);
        WriteChunkHeader(writer, "strf", WaveFormatSize);
        writer.Write((short)1);
        writer.Write((short)Channels);
        writer.Write(SampleRate);
        writer.Write(SampleRate * BlockAlign);
        writer.Write((short)BlockAlign);
        writer.Write((short)(BytesPerSample * 8));
        writer.Write((short)0);
        EndChunk(writer, audioList);

        EndChunk(writer, headers);

        // Slike i zvuk naizmenično; indeks pamti mesto svakog dela od reči "movi".
        var movi = BeginChunk(writer, "LIST", "movi");
        var moviStart = movi + 8;
        var index = new List<(string Id, int Offset, int Size)>();
        for (var frame = 0; frame < frameCount; frame++)
        {
            var pixels = new byte[frameBytes];
            Array.Fill(pixels, (byte)SyntheticVideoWriter.GetLevel(frame));
            index.Add(("00db", (int)(stream.Position - moviStart), pixels.Length));
            WriteChunk(writer, "00db", pixels);

            var audio = new byte[audioPerFrame * BlockAlign];
            Buffer.BlockCopy(signal, frame * audioPerFrame * Channels * BytesPerSample, audio, 0, audio.Length);
            index.Add(("01wb", (int)(stream.Position - moviStart), audio.Length));
            WriteChunk(writer, "01wb", audio);
        }

        EndChunk(writer, movi);

        WriteChunkHeader(writer, "idx1", index.Count * 16);
        foreach (var (id, offset, size) in index)
        {
            writer.Write(Encoding.ASCII.GetBytes(id));
            writer.Write(KeyFrame);
            writer.Write(offset);
            writer.Write(size);
        }

        EndChunk(writer, riff);
        writer.Flush();
        File.WriteAllBytes(path, stream.ToArray());
    }

    private static void WriteStreamHeader(BinaryWriter writer, string type, string handler, int scale, int rate, int length, int bufferSize, int sampleSize)
    {
        WriteChunkHeader(writer, "strh", StreamHeaderSize);
        writer.Write(Encoding.ASCII.GetBytes(type));
        writer.Write(Encoding.ASCII.GetBytes(handler));
        writer.Write(0);
        writer.Write((short)0);
        writer.Write((short)0);
        writer.Write(0);
        writer.Write(scale);
        writer.Write(rate);
        writer.Write(0);
        writer.Write(length);
        writer.Write(bufferSize);
        writer.Write(-1);
        writer.Write(sampleSize);
        writer.Write((short)0);
        writer.Write((short)0);
        writer.Write((short)(type == "vids" ? Width : 0));
        writer.Write((short)(type == "vids" ? Height : 0));
    }

    private static void WriteChunkHeader(BinaryWriter writer, string id, int size)
    {
        writer.Write(Encoding.ASCII.GetBytes(id));
        writer.Write(size);
    }

    private static void WriteChunk(BinaryWriter writer, string id, byte[] data)
    {
        WriteChunkHeader(writer, id, data.Length);
        writer.Write(data);
        if (data.Length % 2 == 1)
        {
            writer.Write((byte)0);
        }
    }

    // Vraća mesto zaglavlja; veličina se upisuje u EndChunk.
    private static long BeginChunk(BinaryWriter writer, string id, string type)
    {
        var start = writer.BaseStream.Position;
        writer.Write(Encoding.ASCII.GetBytes(id));
        writer.Write(0);
        writer.Write(Encoding.ASCII.GetBytes(type));
        return start;
    }

    private static void EndChunk(BinaryWriter writer, long start)
    {
        var end = writer.BaseStream.Position;
        writer.BaseStream.Position = start + 4;
        writer.Write((int)(end - start - 8));
        writer.BaseStream.Position = end;
    }
}
