namespace VukinamP.Sources.Tools;

/// <summary>
/// Opis spoljnog alata: gde se preuzima, kako se proverava preuzeti fajl (SHA-256 iz fajla kontrolnih suma istog
/// izdanja) i koja je najmanja verzija koja radi. Nov alat je nova definicija u <see cref="ExternalTools"/>.
/// </summary>
public sealed record ExternalToolDefinition
{
    public ExternalToolDefinition(
        string name,
        string fileName,
        Uri downloadUri,
        Uri checksumUri,
        string assetName,
        Version minimumVersion,
        IReadOnlyList<string> versionArguments,
        string? archiveEntryName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(downloadUri);
        ArgumentNullException.ThrowIfNull(checksumUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetName);
        ArgumentNullException.ThrowIfNull(minimumVersion);
        ArgumentNullException.ThrowIfNull(versionArguments);

        if (Path.GetFileName(fileName) != fileName)
        {
            throw new ArgumentException("Ime fajla alata ne sme da sadrži folder.", nameof(fileName));
        }

        Name = name;
        FileName = fileName;
        DownloadUri = downloadUri;
        ChecksumUri = checksumUri;
        AssetName = assetName;
        MinimumVersion = minimumVersion;
        VersionArguments = [.. versionArguments];
        ArchiveEntryName = archiveEntryName;
    }

    /// <summary>Naziv za log i poruke.</summary>
    public string Name { get; }

    /// <summary>Ime programa u folderu alata (npr. <c>yt-dlp.exe</c>).</summary>
    public string FileName { get; }

    /// <summary>Adresa preuzimanja (poslednje izdanje).</summary>
    public Uri DownloadUri { get; }

    /// <summary>Fajl kontrolnih suma istog izdanja.</summary>
    public Uri ChecksumUri { get; }

    /// <summary>Ime preuzetog fajla, po kome se traži njegova suma.</summary>
    public string AssetName { get; }

    /// <summary>Najmanja verzija sa kojom program radi; starija se preuzima ponovo.</summary>
    public Version MinimumVersion { get; }

    /// <summary>Argumenti koji ispisuju verziju (npr. <c>--version</c>).</summary>
    public IReadOnlyList<string> VersionArguments { get; }

    /// <summary>Ime programa unutar ZIP arhive; null kad je preuzeti fajl sam program.</summary>
    public string? ArchiveEntryName { get; }
}
