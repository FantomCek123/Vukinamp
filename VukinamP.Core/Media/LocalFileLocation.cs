using VukinamP.Core.Tracks;

namespace VukinamP.Core.Media;

/// <summary>Lokalni fajl, uvek sa punom (apsolutnom) putanjom.</summary>
public sealed class LocalFileLocation : MediaLocation
{
    public const string Scheme = "file";

    private LocalFileLocation(string fullPath)
    {
        Path = fullPath;
        // Windows ne razlikuje velika i mala slova u putanjama, pa ih Id ne razlikuje.
        // Path čuva originalna slova za prikaz i otvaranje.
        Id = TrackId.Create(Scheme, fullPath.ToLowerInvariant());
    }

    /// <summary>Normalizovana puna putanja sa originalnim velikim i malim slovima.</summary>
    public string Path { get; }

    public override TrackId Id { get; }

    public override string DisplayName => System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>Pravi lokaciju od pune putanje. Relativna putanja nije dozvoljena.</summary>
    public static LocalFileLocation FromPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Bez osnovnog foldera GetFullPath bi koristio trenutni folder procesa, što nije predvidivo.
        if (!System.IO.Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"Putanja '{path}' nije puna; zadaj osnovni folder.", nameof(path));
        }

        return new LocalFileLocation(Normalize(System.IO.Path.GetFullPath(path)));
    }

    /// <summary>Pravi lokaciju od pune ili relativne putanje; relativna se razrešava u odnosu na <paramref name="baseDirectory"/>.</summary>
    public static LocalFileLocation FromPath(string path, string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        if (!System.IO.Path.IsPathFullyQualified(baseDirectory))
        {
            throw new ArgumentException($"Osnovni folder '{baseDirectory}' nije puna putanja.", nameof(baseDirectory));
        }

        return new LocalFileLocation(Normalize(System.IO.Path.GetFullPath(path, baseDirectory)));
    }

    // GetFullPath već rešava ".", ".." i '/' → '\'; ostaje završni separator (koren diska ostaje netaknut).
    private static string Normalize(string fullPath) => System.IO.Path.TrimEndingDirectorySeparator(fullPath);
}
