using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using VukinamP.Sources.Processes;
using VukinamP.Sources.Tools;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Priprema spoljnih alata bez mreže i pravih programa: "program" je tekstualni fajl čiji sadržaj lažni runner
/// ispisuje kao verziju. Provera sume, raspakivanje, zamena stare verzije, neuspesi i deljenje istovremenih zahteva.
/// </summary>
public sealed class ExternalToolManagerTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly ExternalToolDefinition Plain = new(
        name: "Plain",
        fileName: "plain.exe",
        downloadUri: new Uri("https://example.test/plain.exe"),
        checksumUri: new Uri("https://example.test/SUMS"),
        assetName: "plain.exe",
        minimumVersion: new Version(2025, 11, 12),
        versionArguments: [FakeProcessRunner.VersionArgument]);

    private static readonly ExternalToolDefinition Zipped = new(
        name: "Zipped",
        fileName: "zipped.exe",
        downloadUri: new Uri("https://example.test/zipped-win.zip"),
        checksumUri: new Uri("https://example.test/zipped-win.zip.sha256sum"),
        assetName: "zipped-win.zip",
        minimumVersion: new Version(2, 0, 0),
        versionArguments: [FakeProcessRunner.VersionArgument],
        archiveEntryName: "zipped.exe");

    private static readonly ExternalToolDefinition Folder = new(
        name: "Folder",
        fileName: "folder.exe",
        downloadUri: new Uri("https://example.test/folder-shared.zip"),
        checksumUri: new Uri("https://example.test/checksums.sha256"),
        assetName: "folder-shared.zip",
        minimumVersion: null,
        versionArguments: [FakeProcessRunner.VersionArgument],
        archiveDirectoryName: "bin",
        installDirectory: "folder",
        excludedFileNames: ["player.exe"]);

    private readonly TempDirectory _directory = new();
    private readonly FakeProcessRunner _runner = new();
    private readonly FakeFileDownloader _downloader = new();
    private readonly ExternalToolManager _manager;

    public ExternalToolManagerTests()
    {
        _manager = new ExternalToolManager(_directory.Combine("tools"), _runner, _downloader);
    }

    public void Dispose()
    {
        _manager.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task Missing_DownloadsVerifiesAndInstalls()
    {
        PublishPlain("2025.12.01");

        var path = await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        Assert.Equal(_manager.GetPath(Plain), path);
        Assert.Equal("2025.12.01", File.ReadAllText(path));
        Assert.Equal([Plain.DownloadUri, Plain.ChecksumUri], _downloader.Calls);
        Assert.Empty(Directory.GetFiles(Path.Combine(_manager.ToolsDirectory, ExternalToolManager.DownloadFolderName)));
    }

    [Fact]
    public async Task Zipped_ExtractsProgram_WithPowerShellChecksum()
    {
        PublishZipped("deno 2.5.6 (stable, release, x86_64-pc-windows-msvc)", powerShellFormat: true);

        var path = await _manager.EnsureInstalledAsync(Zipped).WaitAsync(Timeout);

        Assert.StartsWith("deno 2.5.6", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_manager.ToolsDirectory, Zipped.AssetName)));
    }

    [Fact]
    public async Task Installed_CurrentVersion_IsNotDownloaded()
    {
        Install(Plain, "2025.11.12");

        await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        Assert.Empty(_downloader.Calls);
        Assert.Equal(1, _runner.CountVersionChecks(Plain.FileName));
    }

    [Fact]
    public async Task Installed_OlderVersion_IsReplaced()
    {
        Install(Plain, "2025.10.22");
        PublishPlain("2025.12.01");

        var path = await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        Assert.Equal("2025.12.01", File.ReadAllText(path));
    }

    [Fact]
    public async Task Installed_NotRunnable_IsReplaced()
    {
        Install(Plain, "broken");
        PublishPlain("2025.12.01");
        _runner.VersionHandler = request => File.ReadAllText(request.FileName) == "broken"
            ? new ProcessRunResult(1, string.Empty, "Error loading Python DLL")
            : new ProcessRunResult(0, File.ReadAllText(request.FileName), string.Empty);

        var path = await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        Assert.Equal("2025.12.01", File.ReadAllText(path));
    }

    [Fact]
    public async Task ChecksumMismatch_Throws_AndInstallsNothing()
    {
        _downloader.Files[Plain.DownloadUri] = Encoding.UTF8.GetBytes("2025.12.01");
        _downloader.Files[Plain.ChecksumUri] = Encoding.UTF8.GetBytes($"{Sha256("something else")}  plain.exe\n");

        var exception = await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout));

        Assert.Contains("ne odgovara", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_manager.GetPath(Plain)));
        Assert.Empty(Directory.GetFiles(Path.Combine(_manager.ToolsDirectory, ExternalToolManager.DownloadFolderName)));
    }

    [Fact]
    public async Task ChecksumFileWithoutAsset_Throws()
    {
        _downloader.Files[Plain.DownloadUri] = Encoding.UTF8.GetBytes("2025.12.01");
        _downloader.Files[Plain.ChecksumUri] = Encoding.UTF8.GetBytes($"{Sha256("a")}  a.exe\n{Sha256("b")}  b.exe\n");

        await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout));
        Assert.False(File.Exists(_manager.GetPath(Plain)));
    }

    [Fact]
    public async Task DownloadFails_Throws_ThenNextCallRetries()
    {
        var exception = await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout));
        Assert.IsType<HttpRequestException>(exception.InnerException);

        PublishPlain("2025.12.01");
        var path = await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task DownloadedVersionTooOld_Throws_AndDeletesIt()
    {
        PublishPlain("2024.01.01");

        var exception = await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout));

        Assert.Contains("2024.1.1", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(_manager.GetPath(Plain)));
    }

    [Fact]
    public async Task ArchiveWithoutProgram_Throws()
    {
        var archive = CreateZip("other.exe", "deno 2.5.6");
        _downloader.Files[Zipped.DownloadUri] = archive;
        _downloader.Files[Zipped.ChecksumUri] = Encoding.UTF8.GetBytes($"{Sha256(archive)}  {Zipped.AssetName}\n");

        await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Zipped).WaitAsync(Timeout));
        Assert.False(File.Exists(_manager.GetPath(Zipped)));
    }

    [Fact]
    public async Task ConcurrentRequests_ShareOneDownload()
    {
        PublishPlain("2025.12.01");
        var release = new TaskCompletionSource();
        _downloader.Gate = release.Task;

        var first = _manager.EnsureInstalledAsync(Plain);
        var second = _manager.EnsureInstalledAsync(Plain);
        release.SetResult();

        Assert.Equal(await first.WaitAsync(Timeout), await second.WaitAsync(Timeout));
        Assert.Equal(1, _downloader.Calls.Count(uri => uri == Plain.DownloadUri));
    }

    [Fact]
    public async Task CallerCancellation_DoesNotStopSharedPreparation()
    {
        PublishPlain("2025.12.01");
        var release = new TaskCompletionSource();
        _downloader.Gate = release.Task;
        using var cancellation = new CancellationTokenSource();

        var cancelled = _manager.EnsureInstalledAsync(Plain, cancellation.Token);
        var other = _manager.EnsureInstalledAsync(Plain);
        await cancellation.CancelAsync();
        release.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        Assert.True(File.Exists(await other.WaitAsync(Timeout)));
    }

    [Fact]
    public async Task VersionIsCheckedOnce_UntilInvalidated()
    {
        Install(Plain, "2025.11.12");

        await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);
        await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);
        Assert.Equal(1, _runner.CountVersionChecks(Plain.FileName));

        _manager.Invalidate(Plain);
        await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);
        Assert.Equal(2, _runner.CountVersionChecks(Plain.FileName));
    }

    [Fact]
    public async Task VersionCheck_UsesTimeoutAndToolsFolder()
    {
        Install(Plain, "2025.11.12");

        await _manager.EnsureInstalledAsync(Plain).WaitAsync(Timeout);

        var request = Assert.Single(_runner.Requests);
        Assert.Equal(ExternalToolManager.VersionCheckTimeout, request.Timeout);
        Assert.Equal(_manager.ToolsDirectory, request.WorkingDirectory);
    }

    [Fact]
    public async Task Folder_ExtractsWholeBinFolder_IntoOwnSubfolder_WithoutExcludedAndOtherFolders()
    {
        PublishFolder("ffmpeg version N-121848-g1c3a4f0e2a-20261130");
        var started = new List<string>();
        _manager.DownloadStarted += (_, e) => started.Add(e.ToolName);

        var path = await _manager.EnsureInstalledAsync(Folder).WaitAsync(Timeout);

        Assert.Equal(Path.Combine(_manager.ToolsDirectory, "folder", "folder.exe"), path);
        Assert.Equal(_manager.GetPath(Folder), path);
        var installed = Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(["folder.exe", "helper.exe", "lib-1.dll"], installed);
        Assert.Equal(["Folder"], started);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_manager.ToolsDirectory, ExternalToolManager.DownloadFolderName)));
    }

    [Fact]
    public async Task Folder_WithoutVersionNumber_ThatRuns_IsNotDownloadedAgain()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_manager.GetPath(Folder))!);
        File.WriteAllText(_manager.GetPath(Folder), "ffmpeg version N-1-gabc built with gcc 15.2.0");

        await _manager.EnsureInstalledAsync(Folder).WaitAsync(Timeout);

        Assert.Empty(_downloader.Calls);
    }

    [Fact]
    public async Task Folder_NotRunnable_IsReplacedAsWholeFolder()
    {
        var directory = Path.GetDirectoryName(_manager.GetPath(Folder))!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(_manager.GetPath(Folder), "broken");
        File.WriteAllText(Path.Combine(directory, "old-1.dll"), "old");
        _runner.VersionHandler = request => File.ReadAllText(request.FileName) == "broken"
            ? new ProcessRunResult(1, string.Empty, "missing dll")
            : new ProcessRunResult(0, File.ReadAllText(request.FileName), string.Empty);
        PublishFolder("new");

        await _manager.EnsureInstalledAsync(Folder).WaitAsync(Timeout);

        Assert.False(File.Exists(Path.Combine(directory, "old-1.dll")));
        Assert.Equal("new", File.ReadAllText(_manager.GetPath(Folder)));
    }

    [Fact]
    public async Task Folder_ArchiveWithoutProgram_Throws_AndReportsFailure()
    {
        var archive = CreateZip(("pkg/bin/other.exe", "x"));
        _downloader.Files[Folder.DownloadUri] = archive;
        _downloader.Files[Folder.ChecksumUri] = Encoding.UTF8.GetBytes($"{Sha256(archive)}  {Folder.AssetName}\n");
        var failed = new List<string>();
        _manager.PreparationFailed += (_, e) => failed.Add(e.ToolName);

        await Assert.ThrowsAsync<ToolInstallException>(() => _manager.EnsureInstalledAsync(Folder).WaitAsync(Timeout));

        Assert.Equal(["Folder"], failed);
        Assert.False(Directory.Exists(Path.Combine(_manager.ToolsDirectory, "folder")));
    }

    [Fact]
    public void Definition_FolderWithoutInstallDirectory_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ExternalToolDefinition(
            "X", "x.exe", new Uri("https://example.test/x.zip"), new Uri("https://example.test/s"), "x.zip", null, ["-version"], archiveDirectoryName: "bin"));
    }

    [Fact]
    public void Constructor_RelativeFolder_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ExternalToolManager("tools", _runner, _downloader));
    }

    [Fact]
    public void Definitions_AreConsistent()
    {
        Assert.Equal(ExternalTools.YtDlp.AssetName, ExternalTools.YtDlp.FileName);
        Assert.Null(ExternalTools.YtDlp.ArchiveEntryName);
        Assert.Equal(ExternalTools.Deno.FileName, ExternalTools.Deno.ArchiveEntryName);
        Assert.Equal(ExternalTools.FfmpegDirectory, ExternalTools.Ffmpeg.InstallDirectory);
        Assert.Null(ExternalTools.Ffmpeg.MinimumVersion);
        Assert.Contains("ffplay.exe", ExternalTools.Ffmpeg.ExcludedFileNames);
        Assert.All([ExternalTools.YtDlp, ExternalTools.Deno, ExternalTools.Ffmpeg], tool =>
        {
            Assert.Equal(Uri.UriSchemeHttps, tool.DownloadUri.Scheme);
            Assert.Equal(Uri.UriSchemeHttps, tool.ChecksumUri.Scheme);
            Assert.EndsWith(tool.AssetName, tool.DownloadUri.AbsolutePath, StringComparison.Ordinal);
        });
    }

    private void Install(ExternalToolDefinition tool, string versionOutput)
    {
        Directory.CreateDirectory(_manager.ToolsDirectory);
        File.WriteAllText(_manager.GetPath(tool), versionOutput);
    }

    private void PublishPlain(string versionOutput)
    {
        _downloader.Files[Plain.DownloadUri] = Encoding.UTF8.GetBytes(versionOutput);
        _downloader.Files[Plain.ChecksumUri] = Encoding.UTF8.GetBytes(
            $"{Sha256("other")}  plain\n{Sha256(versionOutput)}  plain.exe\n{Sha256("x86")}  plain_x86.exe\n");
    }

    private void PublishZipped(string versionOutput, bool powerShellFormat)
    {
        var archive = CreateZip(Zipped.ArchiveEntryName!, versionOutput);
        _downloader.Files[Zipped.DownloadUri] = archive;

        var hash = Sha256(archive);
        var checksum = powerShellFormat
            ? $"\r\nAlgorithm : SHA256\r\nHash      : {hash.ToUpperInvariant()}\r\nPath      : D:\\a\\release\\{Zipped.AssetName}\r\n"
            : $"{hash}  {Zipped.AssetName}\n";

        // PowerShell 5 piše UTF-16 sa BOM-om; čitanje mora da ga prepozna.
        _downloader.Files[Zipped.ChecksumUri] = powerShellFormat
            ? [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(checksum)]
            : Encoding.UTF8.GetBytes(checksum);
    }

    private void PublishFolder(string versionOutput)
    {
        var archive = CreateZip(
            ("folder-shared/bin/folder.exe", versionOutput),
            ("folder-shared/bin/helper.exe", "helper"),
            ("folder-shared/bin/lib-1.dll", "lib"),
            ("folder-shared/bin/player.exe", "player"),
            ("folder-shared/doc/readme.html", "doc"),
            ("folder-shared/LICENSE.txt", "license"));
        _downloader.Files[Folder.DownloadUri] = archive;
        _downloader.Files[Folder.ChecksumUri] = Encoding.UTF8.GetBytes(
            $"{Sha256("other")}  folder-gpl.zip\n{Sha256(archive)}  {Folder.AssetName}\n");
    }

    private static byte[] CreateZip(params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private static byte[] CreateZip(string entryName, string content)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }

        return stream.ToArray();
    }

    private static string Sha256(string content) => Sha256(Encoding.UTF8.GetBytes(content));

    private static string Sha256(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
