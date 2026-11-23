using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using VukinamP.Sources.FileSearch.Index;

namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Pretraga sastavljena za sopstveni indeks: filter (Audio, Folder…) i upit iz teksta. Nema stanja, pa je dele sve
/// niti pretrage; svaka nit ima svog kandidata (<see cref="CreateCandidate"/>).
/// </summary>
public sealed class CompiledSearch
{
    private static readonly CompositeFormat InvalidRegexFormat = CompositeFormat.Parse("Invalid regular expression: {0}");

    private readonly SearchNode? _filter;
    private readonly SearchNode? _expression;

    private CompiledSearch(SearchNode? filter, SearchNode? expression, FileSearchOptions options)
    {
        _filter = filter;
        _expression = expression;
        Options = options;
    }

    public FileSearchOptions Options { get; }

    /// <summary>Da li pretraga propušta sve (prazan tekst, filter Everything).</summary>
    public bool MatchesEverything => _filter is null && _expression is null;

    /// <summary>Sastavlja pretragu; neispravan regularni izraz daje poruku korisniku umesto izuzetka.</summary>
    public static bool TryCompile(
        FileSearchQuery query,
        [NotNullWhen(true)] out CompiledSearch? search,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var expression = SearchQueryParser.Parse(query.Text, query.Options);
            search = new CompiledSearch(CreateFilter(query.Filter), expression, query.Options);
            error = null;
            return true;
        }
        catch (ArgumentException exception)
        {
            search = null;
            error = string.Format(CultureInfo.CurrentCulture, InvalidRegexFormat, exception.Message);
            return false;
        }
    }

    /// <summary>Provera jednog fajla zadatog tekstom (<paramref name="directory"/> je folder u kome je, "" za disk).</summary>
    public bool IsMatch(string directory, string name, bool isFolder)
    {
        using var candidate = CreateCandidate();
        candidate.Load(directory, name, isFolder);
        return IsMatch(candidate);
    }

    internal MatchCandidate CreateCandidate() => new(Options.MatchCase, Options.MatchDiacritics);

    // Filter je jeftin (ekstenzija), pa ide prvi.
    internal bool IsMatch(MatchCandidate candidate) =>
        (_filter is null || _filter.IsMatch(candidate)) && (_expression is null || _expression.IsMatch(candidate));

    internal bool IsMatch(MatchCandidate candidate, FileIndex index, int id)
    {
        candidate.Load(index, id);
        return IsMatch(candidate);
    }

    private static SearchNode? CreateFilter(FileSearchFilter filter)
    {
        if (filter == FileSearchFilter.Folder)
        {
            return new KindNode(folders: true);
        }

        return FileSearchFilters.GetExtensions(filter) is { } extensions ? new ExtensionNode(extensions) : null;
    }
}
