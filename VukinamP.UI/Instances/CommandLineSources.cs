namespace VukinamP.UI.Instances;

/// <summary>
/// Izvori sa komandne linije ("Open with", dvoklik na fajl, prevlačenje na ikonu programa): putanje fajlova i foldera
/// i http(s) linkovi. Relativne putanje se pretvaraju u pune u odnosu na radni folder procesa koji ih je dobio, jer ih
/// prva instanca (drugi radni folder) ne bi razumela.
/// </summary>
public static class CommandLineSources
{
    private static readonly char[] Trimmed = ['"', ' ', '\t'];

    public static IReadOnlyList<string> Normalize(IEnumerable<string> arguments, string currentDirectory)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDirectory);

        var sources = new List<string>();
        foreach (var argument in arguments)
        {
            var source = argument?.Trim(Trimmed);
            if (!string.IsNullOrEmpty(source))
            {
                sources.Add(IsLink(source) ? source : ToFullPath(source, currentDirectory));
            }
        }

        return sources;
    }

    private static bool IsLink(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    // Neispravna putanja ostaje kakva jeste: lanac uvoznika je prijavljuje kao nepodržanu, kao i druge izvore.
    private static string ToFullPath(string source, string currentDirectory)
    {
        try
        {
            return Path.GetFullPath(source, currentDirectory);
        }
        catch (ArgumentException)
        {
            return source;
        }
        catch (NotSupportedException)
        {
            return source;
        }
        catch (PathTooLongException)
        {
            return source;
        }
    }
}
