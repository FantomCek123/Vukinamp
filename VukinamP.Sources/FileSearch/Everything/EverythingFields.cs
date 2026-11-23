namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>
/// Polja stavke u odgovoru programa Everything (<c>EVERYTHING_IPC_QUERY2_REQUEST_*</c>). U odgovoru idu redom po
/// bitu: tekst je dužina u znakovima (32 bita), znaci i nula; veličina i vremena su 64 bita; atributi 32 bita.
/// </summary>
public static class EverythingFields
{
    public const uint Name = 0x0001;
    public const uint Path = 0x0002;
    public const uint FullPathAndName = 0x0004;
    public const uint Extension = 0x0008;
    public const uint Size = 0x0010;
    public const uint DateCreated = 0x0020;
    public const uint DateModified = 0x0040;
    public const uint DateAccessed = 0x0080;
    public const uint Attributes = 0x0100;

    /// <summary>Stavka je folder (<c>EVERYTHING_IPC_FOLDER</c>).</summary>
    public const uint FolderItem = 0x0001;

    /// <summary>Stavka je koren diska (<c>EVERYTHING_IPC_DRIVE</c>).</summary>
    public const uint DriveItem = 0x0002;
}
