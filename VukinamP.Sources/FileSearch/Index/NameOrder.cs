using System.Text.Unicode;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Redosled imena: bez razlike velikih i malih slova (poređenje malih slova, pa su znaci kao <c>_</c> pre slova, kao
/// u Exploreru i Everything-u), pa redom po bajtovima kad su imena ista bez razlike slova. Imena su u UTF-8; dok se razlikuju samo
/// ASCII znaci, porede se direktno bajtovi, a inače se oba imena dekoduju (rezultat je isti, samo sporije).
/// </summary>
internal static class NameOrder
{
    private const byte AsciiLimit = 0x80;
    private const byte UpperA = (byte)'A';
    private const byte UpperZ = (byte)'Z';
    private const int CaseDistance = 'a' - 'A';
    private const int MaxNameLength = 1024;

    public static int Compare(ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        var length = Math.Min(x.Length, y.Length);
        for (var i = 0; i < length; i++)
        {
            var a = x[i];
            var b = y[i];
            if (a == b)
            {
                continue;
            }

            if (a >= AsciiLimit || b >= AsciiLimit)
            {
                return CompareDecoded(x, y);
            }

            var difference = ToLowerAscii(a) - ToLowerAscii(b);
            if (difference != 0)
            {
                return difference;
            }
        }

        return x.Length != y.Length ? x.Length - y.Length : x.SequenceCompareTo(y);
    }

    private static int ToLowerAscii(byte value) => value is >= UpperA and <= UpperZ ? value + CaseDistance : value;

    // Isto pravilo za ceo tekst: znak po znak malim slovima, pa dužina, pa bajtovi.
    private static int CompareDecoded(ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        Span<char> left = stackalloc char[MaxNameLength];
        Span<char> right = stackalloc char[MaxNameLength];
        Utf8.ToUtf16(x, left, out _, out var leftLength);
        Utf8.ToUtf16(y, right, out _, out var rightLength);

        var length = Math.Min(leftLength, rightLength);
        for (var i = 0; i < length; i++)
        {
            var difference = char.ToLowerInvariant(left[i]) - char.ToLowerInvariant(right[i]);
            if (difference != 0)
            {
                return difference;
            }
        }

        return leftLength != rightLength ? leftLength - rightLength : x.SequenceCompareTo(y);
    }
}
