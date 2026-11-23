using System.Text.RegularExpressions;

namespace VukinamP.Sources.Tools;

/// <summary>
/// Pronalazi SHA-256 sumu preuzetog fajla u fajlu kontrolnih suma. Oblici koji se sreću: <c>sha256sum</c> (red
/// "suma  ime", više fajlova, kod yt-dlp-a) i PowerShell <c>Get-FileHash</c> (suma i putanja u različitim redovima, jedan
/// fajl, kod Deno-a). Pravilo: red koji sadrži i sumu i ime fajla; ako takvog nema, a u celom fajlu je tačno jedna suma,
/// to je ona.
/// </summary>
public static partial class ChecksumFile
{
    public static string? FindSha256(string content, string assetName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetName);

        var allHashes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in content.Split('\n'))
        {
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string? hash = null;
            var namesAsset = false;

            foreach (var token in tokens)
            {
                if (Sha256Pattern().IsMatch(token))
                {
                    hash ??= token.ToLowerInvariant();
                    allHashes.Add(token.ToLowerInvariant());
                }
                else if (NamesAsset(token, assetName))
                {
                    namesAsset = true;
                }
            }

            if (hash is not null && namesAsset)
            {
                return hash;
            }
        }

        return allHashes.Count == 1 ? allHashes.First() : null;
    }

    private static bool NamesAsset(string token, string assetName)
    {
        // "*ime" je binarni režim sha256sum-a; putanja (Get-FileHash) se poredi po imenu fajla.
        var name = token.TrimStart('*');
        var lastSeparator = name.LastIndexOfAny(['\\', '/']);
        if (lastSeparator >= 0)
        {
            name = name[(lastSeparator + 1)..];
        }

        return string.Equals(name, assetName, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();
}
