using System.Buffers.Binary;
using System.Text;

namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>
/// Upit za Everything (<c>EVERYTHING_IPC_QUERY2</c>): sedam 32-bitnih brojeva (prozor za odgovor, oznaka odgovora,
/// prekidači, od koje stavke, koliko stavki, koja polja, redosled), pa tekst pretrage u UTF-16 sa nulom na kraju.
/// Filter se dodaje tekstu u sintaksi programa Everything (<c>ext:…</c>), a regularni izraz ide kroz funkciju
/// <c>regex:</c>, da bi radio zajedno sa filterom.
/// </summary>
public static class EverythingQuery
{
    /// <summary>Oznaka poruke WM_COPYDATA za upit u UTF-16 (<c>EVERYTHING_IPC_COPYDATA_QUERY2W</c>).</summary>
    public const uint CopyDataCommand = 18;

    /// <summary>Polja koja se traže: ime, folder, veličina i vreme izmene.</summary>
    public const uint RequestedFields = EverythingFields.Name | EverythingFields.Path | EverythingFields.Size | EverythingFields.DateModified;

    public const uint MatchCaseFlag = 0x01;
    public const uint MatchWholeWordFlag = 0x02;
    public const uint MatchPathFlag = 0x04;
    public const uint MatchDiacriticsFlag = 0x10;

    private const int HeaderSize = 7 * sizeof(uint);
    private const string RegexFunction = "regex:";
    private const char Quote = '"';
    private const char OrOperator = '|';
    private const string GroupStart = "<";
    private const string GroupEnd = ">";

    /// <summary>Ceo upit za poruku WM_COPYDATA.</summary>
    public static byte[] BuildRequest(FileSearchQuery query, int offset, int count, uint replyWindow, uint replyId)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var search = BuildSearch(query);
        var buffer = new byte[HeaderSize + ((search.Length + 1) * sizeof(char))];
        var span = buffer.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, replyWindow);
        BinaryPrimitives.WriteUInt32LittleEndian(span[4..], replyId);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], GetSearchFlags(query.Options));
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..], (uint)offset);
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..], (uint)count);
        BinaryPrimitives.WriteUInt32LittleEndian(span[20..], RequestedFields);
        BinaryPrimitives.WriteUInt32LittleEndian(span[24..], GetSortType(query.Sort));
        Encoding.Unicode.GetBytes(search, span[HeaderSize..]);
        return buffer;
    }

    /// <summary>Tekst pretrage za Everything: korisnikov tekst i filter.</summary>
    public static string BuildSearch(FileSearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var text = query.Options.Regex ? BuildRegex(query.Text) : query.Text.Trim();

        // "ili" veže jače od razmaka i u Everything-u, ali grupa čuva značenje i kad tekst završava sa "|".
        if (!query.Options.Regex && text.Contains(OrOperator, StringComparison.Ordinal))
        {
            text = GroupStart + text + GroupEnd;
        }

        var filter = FileSearchFilters.ToEverythingSearch(query.Filter);
        if (text.Length == 0)
        {
            return filter;
        }

        return filter.Length == 0 ? text : text + " " + filter;
    }

    public static uint GetSearchFlags(FileSearchOptions options) =>
        (options.MatchCase ? MatchCaseFlag : 0)
        | (options.MatchWholeWord ? MatchWholeWordFlag : 0)
        | (options.MatchPath ? MatchPathFlag : 0)
        | (options.MatchDiacritics ? MatchDiacriticsFlag : 0);

    /// <summary>Redosled u brojevima programa Everything (<c>EVERYTHING_IPC_SORT_*</c>).</summary>
    public static uint GetSortType(FileSearchSort sort)
    {
        var ascending = sort.Column switch
        {
            FileSearchSortColumn.Name => 1u,
            FileSearchSortColumn.Path => 3u,
            FileSearchSortColumn.Size => 5u,
            FileSearchSortColumn.DateModified => 13u,
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort.Column, "Nepoznata kolona."),
        };

        return sort.Descending ? ascending + 1 : ascending;
    }

    private static string BuildRegex(string pattern)
    {
        if (pattern.Length == 0)
        {
            return string.Empty;
        }

        var needsQuotes = pattern.Any(c => char.IsWhiteSpace(c) || c is OrOperator or '<' or '>' or '!');
        return needsQuotes ? RegexFunction + Quote + pattern + Quote : RegexFunction + pattern;
    }
}
