using System.Globalization;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Imena fajlova loga: jedan fajl po danu (<c>VukinamP-20261112.log</c>); kad se napuni, ili ga drži druga instanca
/// programa, nastavlja se u sledećem (<c>VukinamP-20261112-2.log</c>…). Ime počinje datumom, pa se fajlovi u
/// Exploreru ređaju po danima.
/// </summary>
public static class LogFileNames
{
    public const string Prefix = "VukinamP-";
    public const string Extension = ".log";

    /// <summary>Šablon za pretragu fajlova loga u folderu (samo njih briše čišćenje).</summary>
    public const string SearchPattern = Prefix + "*" + Extension;

    public const int FirstIndex = 1;

    private const string DateFormat = "yyyyMMdd";
    private const string IndexSeparator = "-";

    /// <summary>Ime fajla za dan i redni broj (prvi fajl dana nema broj).</summary>
    public static string Build(DateOnly date, int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, FirstIndex);

        var day = date.ToString(DateFormat, CultureInfo.InvariantCulture);
        return index == FirstIndex
            ? Prefix + day + Extension
            : Prefix + day + IndexSeparator + index.ToString(CultureInfo.InvariantCulture) + Extension;
    }

    /// <summary>
    /// Fajlovi za brisanje: svi osim <paramref name="keep"/> najnovijih (po vremenu poslednjeg upisa). Trenutni fajl
    /// (<paramref name="currentPath"/>) se nikad ne briše i računa se među zadržane.
    /// </summary>
    public static IReadOnlyList<string> SelectForDeletion(IReadOnlyList<LogFileInfo> files, int keep, string? currentPath)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);

        var others = files
            .Where(file => !IsSamePath(file.Path, currentPath))
            .OrderByDescending(file => file.LastWriteUtc)
            .ThenByDescending(file => file.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var keepOthers = currentPath is null ? keep : keep - 1;
        return [.. others.Skip(keepOthers).Select(file => file.Path)];
    }

    private static bool IsSamePath(string path, string? other) =>
        other is not null && string.Equals(Path.GetFullPath(path), Path.GetFullPath(other), StringComparison.OrdinalIgnoreCase);
}
