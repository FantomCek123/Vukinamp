using System.Globalization;
using System.Text;

namespace VuknamP.Sources.FileSearch.Matching;

/// <summary>
/// Svođenje teksta za poređenje: mala slova (kad se ne razlikuju velika i mala) i uklanjanje kvačica (kad je "Match
/// Diacritics" isključen: "ć", "č", "é" postaju "c", "c", "e", a "đ" postaje "d"). Svaki znak postaje jedan znak ili
/// nestaje (samostalne kvačice iz rastavljenog zapisa), pa rezultat nikad nije duži od ulaza.
/// </summary>
internal static class TextFolding
{
    // Tabele pokrivaju latinicu, grčki, ćirilicu i dopunsku latinicu; ostali znakovi idu kroz ToLowerInvariant.
    private const int TableSize = 0x2000;

    // Znak koji pri uklanjanju kvačica nestaje (samostalna kvačica); u imenima fajlova se nikad ne pojavljuje.
    private const char Removed = '\0';

    // Slova sa crtom kroz slovo nemaju rastavljen zapis u Unicode-u, a za pretragu su isto što i osnovno slovo.
    // Mora biti pre tabela: statička polja se postavljaju redom.
    private static readonly Dictionary<char, char> StrokeLetters = new()
    {
        ['đ'] = 'd', ['Đ'] = 'D', ['ł'] = 'l', ['Ł'] = 'L', ['ø'] = 'o', ['Ø'] = 'O', ['ħ'] = 'h', ['Ħ'] = 'H',
        ['ŧ'] = 't', ['Ŧ'] = 'T', ['ƀ'] = 'b', ['ı'] = 'i', ['ŀ'] = 'l', ['Ŀ'] = 'L',
    };

    private static readonly char[] LowerTable = BuildTable(matchCase: false, matchDiacritics: true);
    private static readonly char[] BaseTable = BuildTable(matchCase: true, matchDiacritics: false);
    private static readonly char[] LowerBaseTable = BuildTable(matchCase: false, matchDiacritics: false);

    /// <summary>Svodi <paramref name="source"/> u <paramref name="destination"/> (bar iste dužine); vraća dužinu rezultata.</summary>
    public static int Fold(ReadOnlySpan<char> source, Span<char> destination, bool matchCase, bool matchDiacritics)
    {
        if (matchCase && matchDiacritics)
        {
            source.CopyTo(destination);
            return source.Length;
        }

        var table = matchCase ? BaseTable : matchDiacritics ? LowerTable : LowerBaseTable;
        var length = 0;
        foreach (var c in source)
        {
            if (c < TableSize)
            {
                var folded = table[c];
                if (folded != Removed)
                {
                    destination[length++] = folded;
                }
            }
            else
            {
                destination[length++] = matchCase ? c : char.ToLowerInvariant(c);
            }
        }

        return length;
    }

    /// <summary>Isto za ceo tekst (termini pretrage se svode jednom, pri sastavljanju upita).</summary>
    public static string Fold(string text, bool matchCase, bool matchDiacritics)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0)
        {
            return text;
        }

        var buffer = new char[text.Length];
        var length = Fold(text, buffer, matchCase, matchDiacritics);
        return new string(buffer, 0, length);
    }

    private static char[] BuildTable(bool matchCase, bool matchDiacritics)
    {
        var table = new char[TableSize];
        for (var i = 0; i < TableSize; i++)
        {
            var c = (char)i;
            var folded = matchDiacritics ? c : RemoveDiacritic(c);
            table[i] = matchCase || folded == Removed ? folded : char.ToLowerInvariant(folded);
        }

        return table;
    }

    private static char RemoveDiacritic(char c)
    {
        if (StrokeLetters.TryGetValue(c, out var plain))
        {
            return plain;
        }

        if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        {
            return Removed;
        }

        var decomposed = c.ToString().Normalize(NormalizationForm.FormD);
        if (decomposed.Length < 2)
        {
            return c;
        }

        for (var i = 1; i < decomposed.Length; i++)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(decomposed[i]) != UnicodeCategory.NonSpacingMark)
            {
                return c;
            }
        }

        return decomposed[0];
    }
}
