namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Gde se čuva skinut titl: pored videa (pesme), pod imenom koje se sledeći put samo učita (<c>film.sr.srt</c>,
/// <c>pesma.lrc</c>), a kad u taj folder ne može da se piše, u folder titlova programa.
/// </summary>
public static class DownloadedSubtitles
{
    private const int MaxNumberedCopies = 99;

    /// <summary>Ime fajla: ime videa, oznaka jezika (ako je ima) i ekstenzija formata.</summary>
    public static string GetFileName(string mediaPath, string? languageSuffix, string format)
    {
        ArgumentNullException.ThrowIfNull(mediaPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(format);

        var name = Path.GetFileNameWithoutExtension(mediaPath);
        return string.IsNullOrEmpty(languageSuffix)
            ? $"{name}.{format}"
            : $"{name}.{languageSuffix}.{format}";
    }

    /// <summary>
    /// Upisuje sadržaj i vraća putanju. Isti sadržaj pod tim imenom se ne piše ponovo; drugačiji fajl istog imena ostaje,
    /// a novi dobija broj (<c>film.sr.2.srt</c>). Baca <see cref="IOException"/> kad ne uspe ni rezervni folder.
    /// </summary>
    public static string Save(string mediaPath, string? languageSuffix, string format, byte[] content, string? fallbackFolder)
    {
        ArgumentNullException.ThrowIfNull(mediaPath);
        ArgumentNullException.ThrowIfNull(content);

        var fileName = GetFileName(mediaPath, languageSuffix, format);
        var folder = Path.GetDirectoryName(mediaPath);
        if (!string.IsNullOrEmpty(folder))
        {
            try
            {
                return WriteUnique(folder, fileName, content);
            }
            catch (Exception exception) when (fallbackFolder is not null && exception is IOException or UnauthorizedAccessException)
            {
                // Folder samo za čitanje (DVD, mrežni disk bez prava): ide u folder programa.
            }
        }

        if (fallbackFolder is null)
        {
            throw new IOException("Titl nema gde da se sačuva: " + mediaPath);
        }

        try
        {
            Directory.CreateDirectory(fallbackFolder);
            return WriteUnique(fallbackFolder, fileName, content);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException("Titl ne može da se sačuva u " + fallbackFolder, exception);
        }
    }

    private static string WriteUnique(string folder, string fileName, byte[] content)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var copy = 1; copy <= MaxNumberedCopies; copy++)
        {
            var path = Path.Combine(folder, copy == 1 ? fileName : $"{stem}.{copy}{extension}");
            if (File.Exists(path))
            {
                if (File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
                {
                    return path;
                }

                continue;
            }

            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
            }

            return path;
        }

        throw new IOException("Previše titlova istog imena u " + folder);
    }
}
