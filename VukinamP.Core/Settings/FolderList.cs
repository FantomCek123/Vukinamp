using System.Collections;

namespace VukinamP.Core.Settings;

/// <summary>
/// Nepromenljiv spisak foldera (vrednost podešavanja <see cref="FolderListSetting"/>). Jednakost je po sadržaju i
/// redosledu, bez razlike velikih i malih slova (Windows putanje), pa podešavanja prepoznaju da se ništa nije promenilo.
/// </summary>
public sealed class FolderList : IReadOnlyList<string>, IEquatable<FolderList>
{
    private const string TextSeparator = "; ";

    private readonly string[] _folders;

    private FolderList(string[] folders)
    {
        _folders = folders;
    }

    public static FolderList Empty { get; } = new([]);

    public int Count => _folders.Length;

    public string this[int index] => _folders[index];

    /// <summary>Spisak od datih putanja, redom (bez provere; za to je <see cref="FolderListSetting.Validate"/>).</summary>
    public static FolderList From(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);

        var array = folders.ToArray();
        if (Array.Exists(array, folder => folder is null))
        {
            throw new ArgumentException("Spisak foldera ne sme da sadrži null.", nameof(folders));
        }

        return array.Length == 0 ? Empty : new FolderList(array);
    }

    /// <summary>Da li je folder već u spisku (ista putanja, i sa kosom crtom na kraju ili bez nje).</summary>
    public bool Contains(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Array.Exists(_folders, existing => IsSameFolder(existing, folder));
    }

    /// <summary>Isti folder: bez razlike slova i bez obzira na kosu crtu na kraju.</summary>
    public static bool IsSameFolder(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right), StringComparison.OrdinalIgnoreCase);
    }

    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)_folders).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(FolderList? other)
    {
        if (other is null || other.Count != Count)
        {
            return false;
        }

        for (var index = 0; index < Count; index++)
        {
            if (!string.Equals(_folders[index], other._folders[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is FolderList other && Equals(other);

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var folder in _folders)
        {
            hash.Add(folder, StringComparer.OrdinalIgnoreCase);
        }

        return hash.ToHashCode();
    }

    /// <summary>Folderi odvojeni sa "; " (za opis podrazumevane vrednosti i log).</summary>
    public override string ToString() => string.Join(TextSeparator, _folders);
}
