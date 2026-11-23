using System.Text;
using System.Text.RegularExpressions;

namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Sastavlja tekst pretrage u upit, po sintaksi programa Everything (podskup):
/// <list type="bullet">
/// <item>razmak odvaja termine koji svi moraju da se poklope ("i");</item>
/// <item><c>|</c> između termina je "ili" i veže jače od razmaka (<c>a b|c</c> je "a i (b ili c)");</item>
/// <item><c>!</c> ispred termina je "ne";</item>
/// <item>navodnici čuvaju razmake i znakove <c>|</c> i <c>!</c> kao tekst;</item>
/// <item>termin sa <c>*</c> ili <c>?</c> mora da obuhvati celo ime;</item>
/// <item>termin sa <c>\</c> se traži u celoj putanji;</item>
/// <item>funkcije <c>ext:</c>, <c>file:</c>, <c>folder:</c>, <c>path:</c>, <c>parent:</c> (direktno u folderu) i
/// <c>regex:</c>; nepoznata funkcija je običan tekst.</item>
/// </list>
/// Uz "Enable Regex" ceo tekst je jedan regularni izraz.
/// </summary>
internal static class SearchQueryParser
{
    private const char Quote = '"';
    private const char OrOperator = '|';
    private const char NotOperator = '!';
    private const char FunctionSeparator = ':';
    private const char PathSeparator = '\\';

    private const string ExtensionFunction = "ext";
    private const string FileFunction = "file";
    private const string FolderFunction = "folder";
    private const string PathFunction = "path";
    private const string RegexFunction = "regex";
    private const string ParentFunction = "parent";

    // Izraz koji ne može bez vraćanja (npr. povratne reference) dobija granicu po proveri, da loš izraz ne zaledi pretragu.
    private static readonly TimeSpan BacktrackingTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>Upit za tekst; null kad tekst ne postavlja nijedan uslov (prazan, samo razmaci).</summary>
    /// <exception cref="ArgumentException">Neispravan regularni izraz.</exception>
    public static SearchNode? Parse(string text, FileSearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (options.Regex)
        {
            return text.Length == 0 ? null : new RegexNode(CreateRegex(text, options.MatchCase), options.MatchPath);
        }

        var groups = Tokenize(text);
        var nodes = new List<SearchNode>(groups.Count);
        foreach (var group in groups)
        {
            var alternatives = group.Select(token => CreateNode(token, options)).OfType<SearchNode>().ToList();
            if (alternatives.Count == 1)
            {
                nodes.Add(alternatives[0]);
            }
            else if (alternatives.Count > 1)
            {
                nodes.Add(new OrNode(alternatives));
            }
        }

        return nodes.Count switch
        {
            0 => null,
            1 => nodes[0],
            _ => new AndNode(nodes),
        };
    }

    /// <summary>Regularni izraz: bez vraćanja (linearno vreme) kad može, inače sa granicom vremena po proveri.</summary>
    /// <exception cref="ArgumentException">Neispravan izraz.</exception>
    public static Regex CreateRegex(string pattern, bool matchCase)
    {
        var options = RegexOptions.CultureInvariant | (matchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
        try
        {
            return new Regex(pattern, options | RegexOptions.NonBacktracking);
        }
        catch (NotSupportedException)
        {
            return new Regex(pattern, options, BacktrackingTimeout);
        }
    }

    // Grupe termina povezanih sa "ili"; grupe se povezuju sa "i".
    private static List<List<Token>> Tokenize(string text)
    {
        var groups = new List<List<Token>>();
        var term = new StringBuilder();
        var isStarted = false;
        var isQuoted = false;
        var startsWithQuote = false;
        var isNegated = false;
        var isOrPending = false;

        void EndTerm()
        {
            if (isStarted)
            {
                var token = new Token(term.ToString(), isNegated, startsWithQuote);
                if (isOrPending && groups.Count > 0)
                {
                    groups[^1].Add(token);
                }
                else
                {
                    groups.Add([token]);
                }

                isOrPending = false;
            }

            term.Clear();
            isStarted = false;
            startsWithQuote = false;
            isNegated = false;
        }

        foreach (var c in text)
        {
            if (!isQuoted && char.IsWhiteSpace(c))
            {
                EndTerm();
            }
            else if (!isQuoted && c == OrOperator)
            {
                EndTerm();
                isOrPending = true;
            }
            else if (c == Quote)
            {
                startsWithQuote |= !isStarted;
                isQuoted = !isQuoted;
                isStarted = true;
            }
            else if (!isQuoted && c == NotOperator && !isStarted)
            {
                isNegated = !isNegated;
            }
            else
            {
                term.Append(c);
                isStarted = true;
            }
        }

        EndTerm();
        return groups;
    }

    private static SearchNode? CreateNode(Token token, FileSearchOptions options)
    {
        var node = token.IsLiteral ? CreateTermNode(token.Text, options, forcePath: false) : CreateFunctionOrTermNode(token.Text, options);
        return node is not null && token.IsNegated ? new NotNode(node) : node;
    }

    private static SearchNode? CreateFunctionOrTermNode(string text, FileSearchOptions options)
    {
        var colon = text.IndexOf(FunctionSeparator, StringComparison.Ordinal);
        if (colon > 0)
        {
            var name = text[..colon];
            var argument = text[(colon + 1)..];
            if (name.Equals(ExtensionFunction, StringComparison.OrdinalIgnoreCase))
            {
                return new ExtensionNode(FileSearchFilters.ParseExtensions(argument));
            }

            if (name.Equals(FileFunction, StringComparison.OrdinalIgnoreCase))
            {
                return WithKind(folders: false, CreateTermNode(argument, options, forcePath: false));
            }

            if (name.Equals(FolderFunction, StringComparison.OrdinalIgnoreCase))
            {
                return WithKind(folders: true, CreateTermNode(argument, options, forcePath: false));
            }

            if (name.Equals(PathFunction, StringComparison.OrdinalIgnoreCase))
            {
                return CreateTermNode(argument, options, forcePath: true);
            }

            if (name.Equals(ParentFunction, StringComparison.OrdinalIgnoreCase))
            {
                return argument.Length == 0 ? null : new ParentNode(argument);
            }

            if (name.Equals(RegexFunction, StringComparison.OrdinalIgnoreCase))
            {
                return argument.Length == 0 ? null : new RegexNode(CreateRegex(argument, options.MatchCase), options.MatchPath);
            }
        }

        return CreateTermNode(text, options, forcePath: false);
    }

    private static SearchNode WithKind(bool folders, SearchNode? term) =>
        term is null ? new KindNode(folders) : new AndNode([new KindNode(folders), term]);

    private static SearchNode? CreateTermNode(string text, FileSearchOptions options, bool forcePath)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var inPath = forcePath || options.MatchPath || text.Contains(PathSeparator, StringComparison.Ordinal);
        var folded = TextFolding.Fold(text, options.MatchCase, options.MatchDiacritics);
        if (folded.Length == 0)
        {
            return null;
        }

        return WildcardPattern.HasWildcards(folded)
            ? new WildcardNode(folded, inPath)
            : new TextNode(folded, options.MatchWholeWord, inPath);
    }

    /// <param name="IsLiteral">Termin počinje navodnicima: tekst, nikad funkcija.</param>
    private readonly record struct Token(string Text, bool IsNegated, bool IsLiteral);
}
