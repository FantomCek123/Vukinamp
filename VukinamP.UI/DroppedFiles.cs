namespace VukinamP.UI;

/// <summary>
/// Šta je prevučeno u prozor: putanje fajlova i foldera iz Explorera (<see cref="DataFormats.FileDrop"/>), a ako
/// njih nema, linkovi iz pregledača (tekst sa jednim ili više http(s) linkova, npr. YouTube video ili plejlista).
/// Koji izvori zaista daju pesme odlučuje lanac uvoznika.
/// </summary>
public static class DroppedFiles
{
    public static bool HasFiles(IDataObject? data) => GetPaths(data).Count > 0;

    public static IReadOnlyList<string> GetPaths(IDataObject? data)
    {
        if (data is null)
        {
            return [];
        }

        if (data.GetDataPresent(DataFormats.FileDrop))
        {
            return data.GetData(DataFormats.FileDrop) is string[] paths ? paths : [];
        }

        return data.GetDataPresent(DataFormats.UnicodeText) && data.GetData(DataFormats.UnicodeText) is string text
            ? GetLinks(text)
            : [];
    }

    /// <summary>Http(s) linkovi iz teksta, po jedan u redu (ostali redovi se preskaču).</summary>
    public static IReadOnlyList<string> GetLinks(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return
        [
            .. text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(IsLink),
        ];
    }

    private static bool IsLink(string line) =>
        Uri.TryCreate(line, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
