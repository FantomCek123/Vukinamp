using System.Globalization;

namespace VukinamP.Sources.Folders;

/// <summary>
/// Poređenje imena kao u Windows Exploreru: brojevi u imenu se porede po vrednosti, pa "2 - Pesma" ide pre
/// "10 - Pesma", a ostatak bez razlike velikih i malih slova. Vodeće nule ("01" i "1") i velika slova odlučuju tek
/// kad je sve ostalo isto, pa je redosled uvek isti.
/// </summary>
/// <remarks>Imena fajlova se porede bez ekstenzije (vidi <see cref="CompareFileNames"/>), da "Pesma" ide pre "Pesma 1".</remarks>
public sealed class NaturalFileNameComparer : IComparer<string>
{
    private static readonly CompareInfo TextComparer = CultureInfo.InvariantCulture.CompareInfo;

    public static NaturalFileNameComparer Instance { get; } = new();

    /// <summary>Poredi putanje po imenu fajla bez ekstenzije, pa po ekstenziji.</summary>
    public int CompareFileNames(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var result = Compare(Path.GetFileNameWithoutExtension(left), Path.GetFileNameWithoutExtension(right));
        return result != 0 ? result : Compare(Path.GetExtension(left), Path.GetExtension(right));
    }

    /// <summary>
    /// Putanje poređane kao u Exploreru (prevučeni fajlovi i folderi, izbor u dijalogu): po imenu bez ekstenzije, pa po
    /// ekstenziji. Prazne se izostavljaju.
    /// </summary>
    public IReadOnlyList<string> OrderPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var ordered = paths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList();
        ordered.Sort(CompareFileNames);
        return ordered;
    }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null || y is null)
        {
            return x is null ? -1 : 1;
        }

        var left = x.AsSpan();
        var right = y.AsSpan();

        // Prva razlika u broju vodećih nula; važi samo ako je sve ostalo isto.
        var zeroTieBreak = 0;

        while (!left.IsEmpty && !right.IsEmpty)
        {
            var leftChunk = TakeChunk(ref left, out var leftIsNumber);
            var rightChunk = TakeChunk(ref right, out var rightIsNumber);

            int result;
            if (leftIsNumber && rightIsNumber)
            {
                result = CompareNumbers(leftChunk, rightChunk);
                if (result == 0 && zeroTieBreak == 0)
                {
                    zeroTieBreak = leftChunk.Length.CompareTo(rightChunk.Length);
                }
            }
            else
            {
                result = TextComparer.Compare(leftChunk, rightChunk, CompareOptions.IgnoreCase);
            }

            if (result != 0)
            {
                return result;
            }
        }

        // Kraće ime (ono koje je početak drugog) ide prvo.
        if (left.Length != right.Length)
        {
            return left.Length.CompareTo(right.Length);
        }

        return zeroTieBreak != 0 ? zeroTieBreak : string.CompareOrdinal(x, y);
    }

    // Uzima sledeći niz cifara ili niz ostalih znakova.
    private static ReadOnlySpan<char> TakeChunk(ref ReadOnlySpan<char> text, out bool isNumber)
    {
        isNumber = char.IsAsciiDigit(text[0]);
        var length = 1;
        while (length < text.Length && char.IsAsciiDigit(text[length]) == isNumber)
        {
            length++;
        }

        var chunk = text[..length];
        text = text[length..];
        return chunk;
    }

    // Po vrednosti, za brojeve proizvoljne dužine: bez vodećih nula duži broj je veći, a iste dužine se porede po ciframa.
    private static int CompareNumbers(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        var leftDigits = left.TrimStart('0');
        var rightDigits = right.TrimStart('0');

        var result = leftDigits.Length.CompareTo(rightDigits.Length);
        return result != 0 ? result : leftDigits.SequenceCompareTo(rightDigits);
    }
}
