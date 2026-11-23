namespace VukinamP.Infrastructure.Loudness;

/// <summary>
/// Po čemu se zna da je fajl isti kao kad je izmeren: veličina i vreme poslednje izmene (UTC). Putanja je ključ keša.
/// </summary>
internal readonly record struct FileIdentity(long Size, DateTime LastWriteTimeUtc)
{
    /// <summary>Čita veličinu i vreme izmene; false ako fajl ne postoji.</summary>
    /// <exception cref="IOException">Fajl ne može da se pročita.</exception>
    /// <exception cref="UnauthorizedAccessException">Nema prava pristupa.</exception>
    public static bool TryRead(string path, out FileIdentity identity)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            identity = default;
            return false;
        }

        identity = new FileIdentity(info.Length, info.LastWriteTimeUtc);
        return true;
    }
}
