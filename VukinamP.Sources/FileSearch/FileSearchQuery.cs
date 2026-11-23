namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Jedna pretraga: tekst (sintaksa kao u Everything-u: razmak je "i", <c>|</c> je "ili", <c>!</c> je "ne", navodnici,
/// <c>*</c> i <c>?</c>, <c>ext:</c>, <c>file:</c>, <c>folder:</c>, <c>path:</c>, <c>regex:</c>), filter, prekidači i
/// redosled. Poredi se po vrednosti, pa keš rezultata prepoznaje istu pretragu.
/// </summary>
public sealed record FileSearchQuery
{
    public FileSearchQuery(string? text, FileSearchFilter filter, FileSearchOptions options, FileSearchSort sort)
    {
        Text = text ?? string.Empty;
        Filter = filter;
        Options = options;
        Sort = sort;
    }

    public string Text { get; }

    public FileSearchFilter Filter { get; }

    public FileSearchOptions Options { get; }

    public FileSearchSort Sort { get; }
}
