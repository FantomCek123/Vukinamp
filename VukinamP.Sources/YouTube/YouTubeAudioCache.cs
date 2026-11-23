using System.Text;

namespace VukinamP.Sources.YouTube;

/// <summary>
/// Fajlovi skinutih YouTube pesama u folderu keša (<c>IAppPaths.CacheDirectory</c>). Ime fajla je VideoId zapisan
/// heksadecimalno (<c>yt-…​.m4a</c>), jer VideoId razlikuje velika i mala slova, a Windows ne. Vreme izmene fajla je
/// vreme poslednjeg korišćenja (pa nema posebnog indeksa koji bi mogao da se raziđe sa fajlovima). Kad keš pređe
/// granicu, brišu se pesme koje najduže nisu korišćene, osim zaštićenih (one koje sviraju ili su upravo pripremljene);
/// fajl koji je otvoren se preskače.
/// </summary>
public sealed class YouTubeAudioCache
{
    /// <summary>Početak imena svih fajlova keša; drugi fajlovi u folderu se ne diraju.</summary>
    public const string FilePrefix = "yt-";

    /// <summary>Nastavak gotove pesme (yt-dlp skida <c>bestaudio[ext=m4a]</c>).</summary>
    public const string AudioExtension = ".m4a";

    /// <summary>Nastavak sačuvanih podataka o videu (yt-dlp JSON) koje uvoz ostavlja za skidanje.</summary>
    public const string InfoExtension = ".info.json";

    /// <summary>
    /// Ostaci prekinutog skidanja (<c>.part</c> i slično) i sačuvani podaci o videu stariji od ovoga se brišu. Podaci
    /// o videu sadrže privremene linkove za stream (važe nekoliko sati), pa se posle ovoliko i ne koriste.
    /// </summary>
    public static readonly TimeSpan StalePartialAge = TimeSpan.FromHours(1);

    private readonly TimeProvider _timeProvider;

    public YouTubeAudioCache(string directory, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("Folder keša mora biti puna putanja.", nameof(directory));
        }

        Directory = directory;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Directory { get; }

    /// <summary>Gde stoji (ili će stajati) pesma.</summary>
    public string GetPath(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        return Path.Combine(Directory, FilePrefix + Convert.ToHexStringLower(Encoding.ASCII.GetBytes(videoId)) + AudioExtension);
    }

    /// <summary>Gde uvoz čuva podatke o videu, da skidanje ne bi ponovo pitalo YouTube (<c>--load-info-json</c>).</summary>
    public string GetInfoPath(string videoId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);

        return Path.Combine(Directory, FilePrefix + Convert.ToHexStringLower(Encoding.ASCII.GetBytes(videoId)) + InfoExtension);
    }

    /// <summary>Da li postoje sveži podaci o videu (mlađi od <see cref="StalePartialAge"/>).</summary>
    public bool HasFreshInfo(string videoId)
    {
        var path = GetInfoPath(videoId);
        try
        {
            return File.Exists(path) && _timeProvider.GetUtcNow().UtcDateTime - File.GetLastWriteTimeUtc(path) < StalePartialAge;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Čuva podatke o videu (JSON od yt-dlp-a); neuspeh se preskače, jer skidanje radi i bez njih.</summary>
    public void SaveInfo(string videoId, string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(GetInfoPath(videoId), json);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Bez sačuvanih podataka skidanje samo traje nekoliko sekundi duže.
        }
    }

    /// <summary>Briše sačuvane podatke o videu (iskorišćeni ili neispravni).</summary>
    public void DeleteInfo(string videoId)
    {
        try
        {
            File.Delete(GetInfoPath(videoId));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Briše ih kasnije čišćenje keša.
        }
    }

    /// <summary>Beleži da je pesma upravo korišćena; fajl koji je nestao ili je zaključan se preskače.</summary>
    public void Touch(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            File.SetLastWriteTimeUtc(path, _timeProvider.GetUtcNow().UtcDateTime);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Pogrešno vreme korišćenja znači samo da će pesma ranije biti obrisana.
        }
    }

    /// <summary>Ukupna veličina gotovih pesama u kešu.</summary>
    public long GetSize() => ListAudioFiles().Sum(file => file.Length);

    /// <summary>
    /// Briše najduže nekorišćene pesme dok keš ne bude najviše <paramref name="limitBytes"/>, i stare ostatke
    /// prekinutog skidanja. Zaštićene putanje se ne brišu. Vraća broj obrisanih fajlova.
    /// </summary>
    public int Trim(long limitBytes, IReadOnlyCollection<string> protectedPaths)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limitBytes);
        ArgumentNullException.ThrowIfNull(protectedPaths);

        if (!System.IO.Directory.Exists(Directory))
        {
            return 0;
        }

        var isProtected = new HashSet<string>(protectedPaths.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        var deleted = DeleteStalePartials(isProtected);

        var files = ListAudioFiles().OrderBy(file => file.LastWriteTimeUtc).ToList();
        var total = files.Sum(file => file.Length);
        foreach (var file in files)
        {
            if (total <= limitBytes)
            {
                break;
            }

            // Veličina se uzima pre brisanja: FileInfo posle brisanja više ne zna dužinu.
            var length = file.Length;
            if (isProtected.Contains(file.FullName) || !TryDelete(file))
            {
                continue;
            }

            total -= length;
            deleted++;
        }

        return deleted;
    }

    private List<FileInfo> ListAudioFiles()
    {
        try
        {
            return new DirectoryInfo(Directory)
                .EnumerateFiles(FilePrefix + "*" + AudioExtension)
                .Where(file => file.Name.EndsWith(AudioExtension, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }

    private int DeleteStalePartials(HashSet<string> isProtected)
    {
        var cutoff = _timeProvider.GetUtcNow().UtcDateTime - StalePartialAge;
        var deleted = 0;
        foreach (var file in new DirectoryInfo(Directory).EnumerateFiles(FilePrefix + "*"))
        {
            if (!file.Name.EndsWith(AudioExtension, StringComparison.OrdinalIgnoreCase)
                && file.LastWriteTimeUtc < cutoff
                && !isProtected.Contains(file.FullName)
                && TryDelete(file))
            {
                deleted++;
            }
        }

        return deleted;
    }

    private static bool TryDelete(FileInfo file)
    {
        try
        {
            file.Delete();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Fajl je otvoren (svira) ili zaključan; ostaje do sledećeg čišćenja.
            return false;
        }
    }
}
