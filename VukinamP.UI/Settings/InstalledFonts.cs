using System.Drawing.Text;

namespace VukinamP.UI.Settings;

/// <summary>Fontovi instalirani u Windowsu (nazivi porodica, po abecedi), za izbor fonta prozora i titlova.</summary>
public static class InstalledFonts
{
    /// <summary>Font prozora i titlova dok korisnik ne izabere drugi (font Windowsa).</summary>
    public const string DefaultFamily = "Segoe UI";

    private static readonly Lazy<IReadOnlyList<string>> Families = new(LoadFamilies);

    /// <summary>Nazivi porodica; čitaju se jednom (font instaliran dok program radi vidi se posle ponovnog pokretanja).</summary>
    public static IReadOnlyList<string> Names => Families.Value;

    public static bool IsInstalled(string family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return Names.Any(name => string.Equals(name, family, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Izabrani font ako je instaliran, inače <see cref="DefaultFamily"/> (npr. font je u međuvremenu uklonjen).</summary>
    public static string Resolve(string family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return family.Length > 0 && IsInstalled(family) ? family : DefaultFamily;
    }

    private static IReadOnlyList<string> LoadFamilies()
    {
        using var collection = new InstalledFontCollection();
        return [.. collection.Families.Select(family => family.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
    }
}
