namespace VukinamP.Sources.Tools;

/// <summary>
/// Opis spoljnog alata: gde se preuzima, kako se proverava preuzeti fajl (SHA-256 iz fajla kontrolnih suma istog
/// izdanja) i koja je najmanja verzija koja radi. Nov alat je nova definicija u <see cref="ExternalTools"/>.
/// </summary>
public sealed record ExternalToolDefinition
{
    /// <param name="minimumVersion">Najmanja verzija; null znači da je dovoljno da se program pokrene.</param>
    /// <param name="archiveEntryName">Ime programa unutar ZIP arhive (samo on se raspakuje).</param>
    /// <param name="archiveDirectoryName">
    /// Folder unutar ZIP arhive čiji se svi fajlovi raspakuju (program sa svojim DLL-ovima, npr. <c>bin</c> kod FFmpeg-a);
    /// tada je obavezan <paramref name="installDirectory"/>.
    /// </param>
    /// <param name="installDirectory">Podfolder foldera alata u kome alat stoji; null je sam folder alata.</param>
    /// <param name="excludedFileNames">Fajlovi iz <paramref name="archiveDirectoryName"/> koji se ne raspakuju.</param>
    public ExternalToolDefinition(
        string name,
        string fileName,
        Uri downloadUri,
        Uri checksumUri,
        string assetName,
        Version? minimumVersion,
        IReadOnlyList<string> versionArguments,
        string? archiveEntryName = null,
        string? archiveDirectoryName = null,
        string? installDirectory = null,
        IReadOnlyList<string>? excludedFileNames = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(downloadUri);
        ArgumentNullException.ThrowIfNull(checksumUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetName);
        ArgumentNullException.ThrowIfNull(versionArguments);

        if (Path.GetFileName(fileName) != fileName)
        {
            throw new ArgumentException("Ime fajla alata ne sme da sadrži folder.", nameof(fileName));
        }

        if (installDirectory is not null && (string.IsNullOrWhiteSpace(installDirectory) || Path.GetFileName(installDirectory) != installDirectory))
        {
            throw new ArgumentException("Podfolder alata mora biti jedno ime, bez putanje.", nameof(installDirectory));
        }

        if (archiveDirectoryName is not null && (installDirectory is null || archiveEntryName is not null))
        {
            throw new ArgumentException("Raspakivanje celog foldera traži podfolder alata i ne ide uz ime jednog programa.", nameof(archiveDirectoryName));
        }

        Name = name;
        FileName = fileName;
        DownloadUri = downloadUri;
        ChecksumUri = checksumUri;
        AssetName = assetName;
        MinimumVersion = minimumVersion;
        VersionArguments = [.. versionArguments];
        ArchiveEntryName = archiveEntryName;
        ArchiveDirectoryName = archiveDirectoryName;
        InstallDirectory = installDirectory;
        ExcludedFileNames = excludedFileNames is null ? [] : [.. excludedFileNames];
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

    /// <summary>Najmanja verzija sa kojom program radi; starija se preuzima ponovo. Null: svaka koja se pokreće.</summary>
    public Version? MinimumVersion { get; }

    /// <summary>Argumenti koji ispisuju verziju (npr. <c>--version</c>).</summary>
    public IReadOnlyList<string> VersionArguments { get; }

    /// <summary>Ime programa unutar ZIP arhive; null kad je preuzeti fajl sam program.</summary>
    public string? ArchiveEntryName { get; }

    /// <summary>Folder unutar ZIP arhive čiji se svi fajlovi raspakuju u <see cref="InstallDirectory"/>.</summary>
    public string? ArchiveDirectoryName { get; }

    /// <summary>Podfolder foldera alata; null kad je program direktno u folderu alata.</summary>
    public string? InstallDirectory { get; }

    /// <summary>Fajlovi iz <see cref="ArchiveDirectoryName"/> koji se preskaču (ne trebaju programu).</summary>
    public IReadOnlyList<string> ExcludedFileNames { get; }
}
