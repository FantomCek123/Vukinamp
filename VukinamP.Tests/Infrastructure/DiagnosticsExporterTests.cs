using System.IO.Compression;
using VukinamP.Infrastructure.Diagnostics;
using VukinamP.Infrastructure.Paths;
using VukinamP.UI.Diagnostics;

namespace VukinamP.Tests.Infrastructure;

public sealed class DiagnosticsExporterTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string AppDirectory => _directory.Combine("app");

    private AppPaths CreatePaths()
    {
        Directory.CreateDirectory(AppDirectory);
        File.WriteAllText(Path.Combine(AppDirectory, AppPaths.PortableMarkerFileName), string.Empty);
        return AppPaths.Resolve(AppDirectory, _directory.Combine("local"));
    }

    [Fact]
    public void Export_PacksLogsSettingsSessionAndSummary_WithoutOtherFiles()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.LogsDirectory);
        File.WriteAllText(Path.Combine(paths.LogsDirectory, "VukinamP-2026-11-13.log"), "prvi");
        File.WriteAllText(Path.Combine(paths.LogsDirectory, "VukinamP-2026-11-14.log"), "drugi");
        File.WriteAllText(Path.Combine(paths.LogsDirectory, "notes.txt"), "ne ulazi");
        File.WriteAllText(Path.Combine(paths.LogsDirectory, "other.log"), "ni ovo");
        File.WriteAllText(paths.SettingsFile, "{ \"version\": 1 }");
        File.WriteAllText(paths.SessionFile, "{ \"session\": 1 }");
        Directory.CreateDirectory(paths.CacheDirectory);
        File.WriteAllText(Path.Combine(paths.CacheDirectory, "song.m4a"), "audio");
        var zip = _directory.Combine("out", "log.zip");

        var count = DiagnosticsExporter.Export(paths, zip, ["VukinamP 1.0", "Portable mode: yes"]);

        using var archive = ZipFile.OpenRead(zip);
        var names = archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            ["diagnostics.txt", "logs/VukinamP-2026-11-13.log", "logs/VukinamP-2026-11-14.log", "session.json", "settings.json"],
            names);
        Assert.Equal(5, count);
        Assert.Equal("drugi", Read(archive, "logs/VukinamP-2026-11-14.log"));

        var summary = Read(archive, DiagnosticsExporter.SummaryEntryName);
        Assert.StartsWith("VukinamP 1.0" + Environment.NewLine + "Portable mode: yes", summary, StringComparison.Ordinal);
        Assert.Contains("  settings.json", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Skipped", summary, StringComparison.Ordinal);
        Assert.False(File.Exists(zip + ".tmp"));
    }

    [Fact]
    public void Export_ReadsLogThatIsOpenForWriting()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.LogsDirectory);
        var log = Path.Combine(paths.LogsDirectory, "VukinamP-2026-11-14.log");

        // Isto kako ga drži LogFileWriter dok program radi.
        using (var writer = new StreamWriter(new FileStream(log, FileMode.Append, FileAccess.Write, FileShare.Read | FileShare.Delete)))
        {
            writer.Write("upravo se piše");
            writer.Flush();

            DiagnosticsExporter.Export(paths, _directory.Combine("log.zip"), []);
        }

        using var archive = ZipFile.OpenRead(_directory.Combine("log.zip"));
        Assert.Equal("upravo se piše", Read(archive, "logs/VukinamP-2026-11-14.log"));
    }

    [Fact]
    public void Export_WithoutAnyData_StillWritesSummary_AndReplacesOldZip()
    {
        var paths = CreatePaths();
        var zip = _directory.Combine("log.zip");
        File.WriteAllText(zip, "staro");

        var count = DiagnosticsExporter.Export(paths, zip, ["VukinamP"]);

        Assert.Equal(1, count);
        using var archive = ZipFile.OpenRead(zip);
        Assert.Equal(DiagnosticsExporter.SummaryEntryName, Assert.Single(archive.Entries).FullName);
    }

    [Fact]
    public void Export_LockedFile_IsSkippedAndListed()
    {
        var paths = CreatePaths();
        File.WriteAllText(paths.SettingsFile, "{}");
        var zip = _directory.Combine("log.zip");

        using (new FileStream(paths.SettingsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            DiagnosticsExporter.Export(paths, zip, []);
        }

        using var archive = ZipFile.OpenRead(zip);
        Assert.DoesNotContain(archive.Entries, entry => entry.FullName == "settings.json");
        Assert.Contains("Skipped files:", Read(archive, DiagnosticsExporter.SummaryEntryName), StringComparison.Ordinal);
    }

    [Fact]
    public void DescribeSystem_NamesVersionModeAndDataFolder()
    {
        var paths = CreatePaths();

        var lines = LogActions.DescribeSystem(paths, "1.2.3", new DateTimeOffset(2026, 11, 14, 9, 30, 0, TimeSpan.Zero));

        Assert.Equal("VukinamP 1.2.3", lines[0]);
        Assert.Contains("Saved: 2026-11-14 09:30:00 +00:00", lines);
        Assert.Contains("Portable mode: yes", lines);
        Assert.Contains("Data folder: " + paths.RootDirectory, lines);
    }

    [Fact]
    public void SuggestFileName_ContainsTime()
    {
        Assert.Equal("VukinamP-log-20261114-093005.zip", LogActions.SuggestFileName(new DateTime(2026, 11, 14, 9, 30, 5)));
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
