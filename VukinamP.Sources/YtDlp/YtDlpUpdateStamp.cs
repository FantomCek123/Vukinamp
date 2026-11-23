using System.Globalization;

namespace VukinamP.Sources.YtDlp;

/// <summary>
/// Kada je yt-dlp poslednji put proveren za ažuriranje: mali fajl u folderu alata sa vremenom (ISO 8601, UTC). Kad
/// fajla nema ili je neispravan, važi vreme izmene samog <c>yt-dlp.exe</c> (upravo preuzet program je najnoviji), a
/// bez programa vreme nije poznato.
/// </summary>
public static class YtDlpUpdateStamp
{
    private const string TemporarySuffix = ".tmp";

    /// <summary>Vreme poslednje provere, ili null ako se ne zna.</summary>
    public static DateTimeOffset? Read(string stampPath, string toolPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stampPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolPath);

        DateTimeOffset? stamp = null;
        try
        {
            if (File.Exists(stampPath)
                && DateTimeOffset.TryParse(File.ReadAllText(stampPath).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            {
                stamp = parsed;
            }
        }
        catch (IOException)
        {
            // Nečitljiva oznaka znači samo jedno ažuriranje više.
        }
        catch (UnauthorizedAccessException)
        {
        }

        DateTimeOffset? toolTime = File.Exists(toolPath)
            ? new DateTimeOffset(File.GetLastWriteTimeUtc(toolPath), TimeSpan.Zero)
            : null;

        return (stamp, toolTime) switch
        {
            ({ } a, { } b) => a > b ? a : b,
            ({ } a, null) => a,
            (null, { } b) => b,
            _ => null,
        };
    }

    /// <summary>Upisuje vreme provere (preko privremenog fajla, da prekid ne ostavi pola reda).</summary>
    public static void Write(string stampPath, DateTimeOffset time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stampPath);

        var temporaryPath = stampPath + TemporarySuffix;
        File.WriteAllText(temporaryPath, time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        File.Move(temporaryPath, stampPath, overwrite: true);
    }
}
