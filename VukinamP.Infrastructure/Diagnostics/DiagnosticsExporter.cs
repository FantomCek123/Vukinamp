using System.IO.Compression;
using System.Text;
using VukinamP.Core.Paths;
using VukinamP.Infrastructure.Logging;

namespace VukinamP.Infrastructure.Diagnostics;

/// <summary>
/// "Save log": dijagnostika u jedan ZIP fajl za prijavu problema: opis sistema i programa (<c>diagnostics.txt</c>),
/// svi fajlovi loga, podešavanja i stanje sesije. Fajlovi se čitaju i dok ih program drži otvorene (log se upravo
/// piše); fajl koji ne može da se pročita se preskače i navodi u opisu. Pesme, keš i indeks pretrage ne ulaze.
/// </summary>
public static class DiagnosticsExporter
{
    public const string SummaryEntryName = "diagnostics.txt";
    public const string LogsFolderName = "logs/";

    private const string TemporarySuffix = ".tmp";
    private const string IncludedHeader = "Included files:";
    private const string SkippedHeader = "Skipped files:";

    /// <summary>Upisuje ZIP u <paramref name="zipPath"/> (zamenjuje postojeći); vraća koliko je fajlova ušlo.</summary>
    /// <param name="summary">Redovi opisa (verzija, sistem, folder podataka…), na vrhu <c>diagnostics.txt</c>.</param>
    /// <exception cref="IOException">ZIP ne može da se upiše.</exception>
    public static int Export(IAppPaths paths, string zipPath, IEnumerable<string> summary)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentException.ThrowIfNullOrWhiteSpace(zipPath);
        ArgumentNullException.ThrowIfNull(summary);

        var files = new List<(string EntryName, string Path)>();
        if (Directory.Exists(paths.LogsDirectory))
        {
            files.AddRange(Directory.EnumerateFiles(paths.LogsDirectory, LogFileNames.SearchPattern)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(path => (LogsFolderName + Path.GetFileName(path), path)));
        }

        files.Add((Path.GetFileName(paths.SettingsFile), paths.SettingsFile));
        files.Add((Path.GetFileName(paths.SessionFile), paths.SessionFile));

        var directory = Path.GetDirectoryName(Path.GetFullPath(zipPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporary = zipPath + TemporarySuffix;
        var included = new List<string>();
        var skipped = new List<string>();
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var (entryName, path) in files)
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                if (TryAdd(archive, entryName, path, out var problem))
                {
                    included.Add(entryName);
                }
                else
                {
                    skipped.Add(entryName + " (" + problem + ")");
                }
            }

            var text = new StringBuilder();
            foreach (var line in summary)
            {
                text.AppendLine(line);
            }

            text.AppendLine().AppendLine(IncludedHeader);
            included.ForEach(name => text.Append("  ").AppendLine(name));
            if (skipped.Count > 0)
            {
                text.AppendLine().AppendLine(SkippedHeader);
                skipped.ForEach(name => text.Append("  ").AppendLine(name));
            }

            var summaryEntry = archive.CreateEntry(SummaryEntryName, CompressionLevel.Optimal);
            using var writer = new StreamWriter(summaryEntry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(text.ToString());
        }

        File.Move(temporary, zipPath, overwrite: true);
        return included.Count + 1;
    }

    // Log se upravo piše, pa se čita uz deljenje upisa; zaključan ili nestao fajl se samo preskače.
    private static bool TryAdd(ZipArchive archive, string entryName, string path, out string? problem)
    {
        try
        {
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            entry.LastWriteTime = File.GetLastWriteTime(path);
            using var target = entry.Open();
            source.CopyTo(target);
            problem = null;
            return true;
        }
        catch (IOException exception)
        {
            problem = exception.Message;
            return false;
        }
        catch (UnauthorizedAccessException exception)
        {
            problem = exception.Message;
            return false;
        }
    }
}
