using System.Buffers;
using VukinamP.Sources.FileSearch.Index;

namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>
/// Fajl koji se proverava: ime, da li je folder, i (tek kad zatreba) svedeno ime, puna putanja i svedena putanja.
/// Jedan primerak se koristi za mnogo fajlova zaredom (jedan po niti pretrage), pa pretraga ne alocira po fajlu.
/// </summary>
internal sealed class MatchCandidate : IDisposable
{
    /// <summary>Najduže ime (NTFS dozvoljava 255 znakova; koren može biti cela putanja foldera).</summary>
    public const int MaxNameLength = 1024;

    /// <summary>Najduža putanja u Windowsu.</summary>
    public const int MaxPathLength = 32_768;

    private const char Separator = '\\';
    private const char ExtensionDot = '.';

    private readonly bool _matchCase;
    private readonly bool _matchDiacritics;
    private readonly char[] _name = ArrayPool<char>.Shared.Rent(MaxNameLength);
    private readonly char[] _foldedName = ArrayPool<char>.Shared.Rent(MaxNameLength);
    private char[]? _path;
    private char[]? _foldedPath;

    private FileIndex? _index;
    private int _id;
    private string _directory = string.Empty;
    private int _nameLength;
    private int _foldedNameLength;
    private int _pathLength;
    private int _foldedPathLength;

    public MatchCandidate(bool matchCase, bool matchDiacritics)
    {
        _matchCase = matchCase;
        _matchDiacritics = matchDiacritics;
    }

    public bool IsFolder { get; private set; }

    public ReadOnlySpan<char> Name => _name.AsSpan(0, _nameLength);

    /// <summary>Ekstenzija bez tačke; prazno kad je nema.</summary>
    public ReadOnlySpan<char> Extension
    {
        get
        {
            var name = Name;
            var dot = name.LastIndexOf(ExtensionDot);
            return dot < 0 ? default : name[(dot + 1)..];
        }
    }

    public ReadOnlySpan<char> FoldedName
    {
        get
        {
            if (_foldedNameLength < 0)
            {
                _foldedNameLength = TextFolding.Fold(Name, _foldedName, _matchCase, _matchDiacritics);
            }

            return _foldedName.AsSpan(0, _foldedNameLength);
        }
    }

    /// <summary>Puna putanja ("C:\Muzika\pesma.mp3"; za disk "C:").</summary>
    public ReadOnlySpan<char> Path
    {
        get
        {
            if (_pathLength < 0)
            {
                _path ??= ArrayPool<char>.Shared.Rent(MaxPathLength);
                _pathLength = _index is not null ? Math.Max(0, _index.WriteFullPath(_id, _path)) : WriteLoadedPath(_path);
            }

            return _path.AsSpan(0, _pathLength);
        }
    }

    public ReadOnlySpan<char> FoldedPath
    {
        get
        {
            if (_foldedPathLength < 0)
            {
                var path = Path;
                _foldedPath ??= ArrayPool<char>.Shared.Rent(MaxPathLength);
                _foldedPathLength = TextFolding.Fold(path, _foldedPath, _matchCase, _matchDiacritics);
            }

            return _foldedPath.AsSpan(0, _foldedPathLength);
        }
    }

    /// <summary>Stavka indeksa.</summary>
    public void Load(FileIndex index, int id)
    {
        _index = index;
        _id = id;
        _nameLength = index.DecodeName(id, _name);
        IsFolder = index.IsFolder(id);
        ResetDerived();
    }

    /// <summary>Fajl zadat tekstom (testovi, provera pojedinačnog fajla).</summary>
    public void Load(string directory, string name, bool isFolder)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(name);

        _index = null;
        _directory = directory;
        _nameLength = Math.Min(name.Length, MaxNameLength);
        name.AsSpan(0, _nameLength).CopyTo(_name);
        IsFolder = isFolder;
        ResetDerived();
    }

    public void Dispose()
    {
        ArrayPool<char>.Shared.Return(_name);
        ArrayPool<char>.Shared.Return(_foldedName);
        if (_path is not null)
        {
            ArrayPool<char>.Shared.Return(_path);
        }

        if (_foldedPath is not null)
        {
            ArrayPool<char>.Shared.Return(_foldedPath);
        }
    }

    private void ResetDerived()
    {
        _foldedNameLength = -1;
        _pathLength = -1;
        _foldedPathLength = -1;
    }

    private int WriteLoadedPath(Span<char> destination)
    {
        var name = Name;
        if (_directory.Length == 0)
        {
            name.CopyTo(destination);
            return name.Length;
        }

        var needsSeparator = !_directory.EndsWith(Separator);
        var length = _directory.Length + (needsSeparator ? 1 : 0) + name.Length;
        if (length > destination.Length)
        {
            return 0;
        }

        _directory.AsSpan().CopyTo(destination);
        var position = _directory.Length;
        if (needsSeparator)
        {
            destination[position++] = Separator;
        }

        name.CopyTo(destination[position..]);
        return length;
    }
}
