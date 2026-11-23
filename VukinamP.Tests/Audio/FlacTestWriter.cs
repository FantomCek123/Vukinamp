using System.Buffers.Binary;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Najjednostavniji ispravan FLAC (16 bita, 44,1 kHz, VERBATIM podokviri, bez kompresije), da se dekoder
/// Media Foundation-a proveri bez gotovog fajla u repozitorijumu.
/// </summary>
internal static class FlacTestWriter
{
    public const int SampleRate = 44_100;

    private const int BitsPerSample = 16;
    private const int BlockSize = 4096;
    private const int StreamInfoLength = 34;
    private const byte LastMetadataBlockStreamInfo = 0x80;
    private const ushort FrameSyncFixedBlocking = 0xFFF8;
    private const int BlockSizeFromHeaderEnd16Bit = 0b0111;
    private const int SampleRateCode44100 = 0b1001;
    private const int SampleSizeCode16Bit = 0b100;
    private const byte VerbatimSubframeHeader = 0b0000_0010;
    private const int MaxSingleByteFrameNumber = 0x7F;
    private const byte Crc8Polynomial = 0x07;
    private const ushort Crc16Polynomial = 0x8005;

    private static readonly byte[] StreamMarker = "fLaC"u8.ToArray();

    /// <param name="interleaved">Uzorci, kanali naizmenično (L, D, L, D...).</param>
    public static void Write(string path, short[] interleaved, int channels)
    {
        var totalSamples = interleaved.Length / channels;
        var frames = new List<byte[]>();

        var frameNumber = 0;
        for (var start = 0; start < totalSamples; start += BlockSize, frameNumber++)
        {
            var count = Math.Min(BlockSize, totalSamples - start);
            frames.Add(CreateFrame(interleaved, channels, start, count, frameNumber));
        }

        using var output = new MemoryStream();
        output.Write(StreamMarker);
        WriteStreamInfo(output, channels, totalSamples, frames.Min(frame => frame.Length), frames.Max(frame => frame.Length));
        foreach (var frame in frames)
        {
            output.Write(frame);
        }

        File.WriteAllBytes(path, output.ToArray());
    }

    private static void WriteStreamInfo(Stream output, int channels, long totalSamples, int minFrameSize, int maxFrameSize)
    {
        Span<byte> header = stackalloc byte[4];
        header[0] = LastMetadataBlockStreamInfo;
        WriteUInt24(header[1..], StreamInfoLength);
        output.Write(header);

        Span<byte> info = stackalloc byte[StreamInfoLength];
        BinaryPrimitives.WriteUInt16BigEndian(info, BlockSize);
        BinaryPrimitives.WriteUInt16BigEndian(info[2..], BlockSize);
        WriteUInt24(info[4..], minFrameSize);
        WriteUInt24(info[7..], maxFrameSize);
        var packed = ((ulong)SampleRate << 44)
            | ((ulong)(channels - 1) << 41)
            | ((ulong)(BitsPerSample - 1) << 36)
            | (ulong)totalSamples;
        BinaryPrimitives.WriteUInt64BigEndian(info[10..], packed);
        // MD5 ostaje nula = nije izračunat (stackalloc je već nulovan).
        output.Write(info);
    }

    private static byte[] CreateFrame(short[] interleaved, int channels, int start, int count, int frameNumber)
    {
        if (frameNumber > MaxSingleByteFrameNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(frameNumber), "Test FLAC je predugačak.");
        }

        var frame = new List<byte>();
        frame.Add((byte)(FrameSyncFixedBlocking >> 8));
        frame.Add((byte)(FrameSyncFixedBlocking & 0xFF));
        frame.Add((byte)((BlockSizeFromHeaderEnd16Bit << 4) | SampleRateCode44100));
        frame.Add((byte)(((channels - 1) << 4) | (SampleSizeCode16Bit << 1)));
        frame.Add((byte)frameNumber);
        frame.Add((byte)((count - 1) >> 8));
        frame.Add((byte)(count - 1));
        frame.Add(Crc8(frame));

        for (var channel = 0; channel < channels; channel++)
        {
            frame.Add(VerbatimSubframeHeader);
            for (var i = 0; i < count; i++)
            {
                var sample = interleaved[((start + i) * channels) + channel];
                frame.Add((byte)(sample >> 8));
                frame.Add((byte)sample);
            }
        }

        var crc = Crc16(frame);
        frame.Add((byte)(crc >> 8));
        frame.Add((byte)crc);

        return [.. frame];
    }

    private static void WriteUInt24(Span<byte> target, int value)
    {
        target[0] = (byte)(value >> 16);
        target[1] = (byte)(value >> 8);
        target[2] = (byte)value;
    }

    private static byte Crc8(IEnumerable<byte> data)
    {
        byte crc = 0;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80) != 0 ? (byte)((crc << 1) ^ Crc8Polynomial) : (byte)(crc << 1);
            }
        }

        return crc;
    }

    private static ushort Crc16(IEnumerable<byte> data)
    {
        ushort crc = 0;
        foreach (var value in data)
        {
            crc ^= (ushort)(value << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ Crc16Polynomial) : (ushort)(crc << 1);
            }
        }

        return crc;
    }
}
