using System.Buffers.Binary;
using System.Globalization;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Otisak video fajla po kome OpenSubtitles i BSPlayer prepoznaju tačno izdanje: veličina fajla plus zbir prvih i
/// poslednjih 64 KB čitanih kao 64-bitni brojevi (little-endian), uz prelivanje; 16 heksadecimalnih cifara.
/// </summary>
public static class MovieHash
{
    /// <summary>Koliko se čita sa početka i sa kraja fajla.</summary>
    public const int ChunkSize = 64 * 1024;

    /// <summary>Otisak fajla, ili null kad je fajl manji od 64 KB ili ne može da se pročita.</summary>
    public static (string Hash, long Size)? TryCompute(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Compute(stream) is { } hash ? (hash, stream.Length) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Otisak sadržaja toka koji može da se premotava; null kad je kraći od 64 KB.</summary>
    public static string? Compute(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var length = stream.Length;
        if (length < ChunkSize)
        {
            return null;
        }

        var hash = unchecked((ulong)length);
        var buffer = new byte[ChunkSize];

        stream.Position = 0;
        stream.ReadExactly(buffer);
        hash = unchecked(hash + Sum(buffer));

        stream.Position = length - ChunkSize;
        stream.ReadExactly(buffer);
        hash = unchecked(hash + Sum(buffer));

        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }

    private static ulong Sum(ReadOnlySpan<byte> chunk)
    {
        ulong sum = 0;
        for (var offset = 0; offset < chunk.Length; offset += sizeof(ulong))
        {
            sum = unchecked(sum + BinaryPrimitives.ReadUInt64LittleEndian(chunk[offset..]));
        }

        return sum;
    }
}
