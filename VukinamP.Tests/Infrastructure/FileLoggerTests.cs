using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Infrastructure.Logging;

namespace VukinamP.Tests.Infrastructure;

/// <summary>
/// Fajl log kroz fabriku i pravi folder: fajl po danu, nivo, nastavak u sledećem fajlu (pun ili zauzet), brisanje
/// starih fajlova, nedostupan folder i izgubljene poruke, zatvaranje.
/// </summary>
public sealed class FileLoggerTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly DateTimeOffset Start = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
    private const string Category = "VukinamP.Tests.LogTest";

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(Start);

    public FileLoggerTests() => _time.SetLocalTimeZone(TimeZoneInfo.Utc);

    private string LogsPath => _directory.Combine("logs");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Log_WritesToDailyFile_InOrder_AndSkipsLevelsBelowMinimum()
    {
        using (var factory = CreateFactory())
        {
            var logger = factory.CreateLogger(Category);
            Write(logger, LogLevel.Information, "prva");
            Write(logger, LogLevel.Debug, "skrivena");
            Write(logger, LogLevel.Warning, "druga");
        }

        var lines = File.ReadAllLines(Path.Combine(LogsPath, "VukinamP-20261112.log"));

        Assert.Equal(2, lines.Length);
        Assert.StartsWith("2026-11-12 10:00:00.000 INF [", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("] LogTest: prva", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("] LogTest: druga", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Log_FileIsUtf8WithoutBom_AndReadableWhileOpen()
    {
        using var factory = CreateFactory();
        Write(factory.CreateLogger(Category), LogLevel.Information, "ćčšđž");
        Assert.True(factory.Flush(Timeout));

        // Dok program piše, korisnik može da otvori log (npr. u Notepad-u).
        var path = Path.Combine(LogsPath, "VukinamP-20261112.log");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);

        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Contains("ćčšđž", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.Equal(path, factory.CurrentFilePath);
    }

    [Fact]
    public void Log_NewDay_StartsNewFile()
    {
        using (var factory = CreateFactory())
        {
            var logger = factory.CreateLogger(Category);
            Write(logger, LogLevel.Information, "utorak");
            _time.Advance(TimeSpan.FromDays(1));
            Write(logger, LogLevel.Information, "sreda");
        }

        Assert.Contains("utorak", File.ReadAllText(Path.Combine(LogsPath, "VukinamP-20261112.log")), StringComparison.Ordinal);
        Assert.Contains("sreda", File.ReadAllText(Path.Combine(LogsPath, "VukinamP-20261113.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void Log_FileFull_ContinuesInNextFileOfSameDay()
    {
        const int Count = 100;
        var text = new string('x', 500);
        using (var factory = CreateFactory(new FileLoggerOptions(LogsPath) { MaxFileSize = FileLoggerOptions.MinFileSize }))
        {
            var logger = factory.CreateLogger(Category);
            for (var i = 0; i < Count; i++)
            {
                Write(logger, LogLevel.Information, $"{i} {text}");
            }
        }

        var files = Directory.GetFiles(LogsPath, LogFileNames.SearchPattern);
        Assert.True(files.Length >= 3, $"Očekivano bar 3 fajla, ima ih {files.Length}.");
        Assert.All(files, file => Assert.True(new FileInfo(file).Length < FileLoggerOptions.MinFileSize + 1024));

        // Sve poruke su upisane, redom, kroz fajlove 1, 2, 3...
        var lines = Enumerable.Range(1, files.Length)
            .SelectMany(index => File.ReadAllLines(Path.Combine(LogsPath, LogFileNames.Build(new DateOnly(2026, 11, 12), index))))
            .ToList();
        Assert.Equal(Count, lines.Count);
        for (var i = 0; i < Count; i++)
        {
            Assert.Contains($": {i} x", lines[i], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Log_FileHeldByAnotherInstance_UsesNextFile()
    {
        Directory.CreateDirectory(LogsPath);
        var first = Path.Combine(LogsPath, "VukinamP-20261112.log");
        using (new FileStream(first, FileMode.Create, FileAccess.Write, FileShare.Read))
        {
            using var factory = CreateFactory();
            Write(factory.CreateLogger(Category), LogLevel.Information, "druga instanca");
            Assert.True(factory.Flush(Timeout));
            Assert.Equal(Path.Combine(LogsPath, "VukinamP-20261112-2.log"), factory.CurrentFilePath);
        }

        Assert.Equal(0, new FileInfo(first).Length);
        Assert.Contains("druga instanca", File.ReadAllText(Path.Combine(LogsPath, "VukinamP-20261112-2.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void Log_ExistingFileOfSameDay_IsAppended()
    {
        using (var factory = CreateFactory())
        {
            Write(factory.CreateLogger(Category), LogLevel.Information, "prvo pokretanje");
        }

        using (var factory = CreateFactory())
        {
            Write(factory.CreateLogger(Category), LogLevel.Information, "drugo pokretanje");
        }

        var lines = File.ReadAllLines(Path.Combine(LogsPath, "VukinamP-20261112.log"));
        Assert.Equal(2, lines.Length);
        Assert.EndsWith("prvo pokretanje", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("drugo pokretanje", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Log_OldLogFilesAreDeleted_OtherFilesAreKept()
    {
        Directory.CreateDirectory(LogsPath);
        var oldFiles = Enumerable.Range(1, 5).Select(day => Path.Combine(LogsPath, $"VukinamP-202611{day:D2}.log")).ToList();
        for (var i = 0; i < oldFiles.Count; i++)
        {
            File.WriteAllText(oldFiles[i], "stari");
            File.SetLastWriteTimeUtc(oldFiles[i], new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(i));
        }

        var notes = Path.Combine(LogsPath, "beleske.txt");
        var other = Path.Combine(LogsPath, "Drugi-20261101.log");
        File.WriteAllText(notes, "korisnikov fajl");
        File.WriteAllText(other, "drugi program");

        using (var factory = CreateFactory(new FileLoggerOptions(LogsPath) { MaxFileCount = 3 }))
        {
            Write(factory.CreateLogger(Category), LogLevel.Information, "nova");
        }

        var remaining = Directory.GetFiles(LogsPath, LogFileNames.SearchPattern).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["VukinamP-20261104.log", "VukinamP-20261105.log", "VukinamP-20261112.log"], remaining);
        Assert.True(File.Exists(notes));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void Log_FolderUnavailable_DoesNotThrow_AndLostCountIsWrittenWhenFolderReturns()
    {
        // Na mestu foldera je fajl, pa folder ne može da se napravi (kao disk samo za čitanje).
        File.WriteAllText(LogsPath, "nije folder");
        var options = new FileLoggerOptions(LogsPath) { RetryDelay = TimeSpan.FromSeconds(30) };
        using (var factory = CreateFactory(options))
        {
            var logger = factory.CreateLogger(Category);
            Write(logger, LogLevel.Information, "izgubljena 1");
            Write(logger, LogLevel.Information, "izgubljena 2");
            Write(logger, LogLevel.Information, "izgubljena 3");
            Assert.True(factory.Flush(Timeout));
            Assert.Null(factory.CurrentFilePath);

            // Pre isteka pauze se ne pokušava ponovo, ni kad je folder već dostupan.
            File.Delete(LogsPath);
            _time.Advance(TimeSpan.FromSeconds(10));
            Write(logger, LogLevel.Information, "izgubljena 4");
            Assert.True(factory.Flush(Timeout));
            Assert.False(Directory.Exists(LogsPath));

            _time.Advance(TimeSpan.FromSeconds(21));
            Write(logger, LogLevel.Information, "posle");
        }

        var lines = File.ReadAllLines(Path.Combine(LogsPath, "VukinamP-20261112.log"));
        Assert.Equal(2, lines.Length);
        Assert.Contains("WRN", lines[0], StringComparison.Ordinal);
        Assert.Contains("Log: 4 poruka loga nije upisano", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("posle", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Log_AfterDispose_IsIgnored()
    {
        var factory = CreateFactory();
        var logger = factory.CreateLogger(Category);
        Write(logger, LogLevel.Information, "pre");
        factory.Dispose();

        Write(logger, LogLevel.Information, "posle");
        factory.Dispose();

        var text = File.ReadAllText(Path.Combine(LogsPath, "VukinamP-20261112.log"));
        Assert.Contains("pre", text, StringComparison.Ordinal);
        Assert.DoesNotContain("posle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Log_FromManyThreads_AllEntriesWritten()
    {
        const int Threads = 8;
        const int PerThread = 200;
        using (var factory = CreateFactory())
        {
            var logger = factory.CreateLogger(Category);
            Parallel.For(0, Threads, thread =>
            {
                for (var i = 0; i < PerThread; i++)
                {
                    Write(logger, LogLevel.Information, $"nit {thread} poruka {i}");
                }
            });
        }

        var lines = File.ReadAllLines(Path.Combine(LogsPath, "VukinamP-20261112.log"));
        Assert.Equal(Threads * PerThread, lines.Length);
    }

    [Fact]
    public void Factory_SameCategory_SameLogger_AndLevelsFollowMinimum()
    {
        using var factory = CreateFactory(new FileLoggerOptions(LogsPath) { MinimumLevel = LogLevel.Warning });
        var logger = factory.CreateLogger(Category);

        Assert.Same(logger, factory.CreateLogger(Category));
        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
        Assert.True(logger.IsEnabled(LogLevel.Critical));
        Assert.False(logger.IsEnabled(LogLevel.None));
        Assert.Null(logger.BeginScope("opseg"));
        Assert.Throws<NotSupportedException>(() => factory.AddProvider(null!));
    }

    [Fact]
    public void Factory_TypedLogger_UsesClassNameAsCategory()
    {
        using (var factory = CreateFactory())
        {
            Write(factory.CreateLogger<FileLoggerTests>(), LogLevel.Information, "tip");
        }

        Assert.Contains("] FileLoggerTests: tip", File.ReadAllText(Path.Combine(LogsPath, "VukinamP-20261112.log")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Debug", LogLevel.Debug)]
    [InlineData("warning", LogLevel.Warning)]
    [InlineData(" TRACE ", LogLevel.Trace)]
    [InlineData("None", LogLevel.None)]
    [InlineData(null, LogLevel.Information)]
    [InlineData("", LogLevel.Information)]
    [InlineData("glasno", LogLevel.Information)]
    [InlineData("2", LogLevel.Information)]
    public void Options_ParseLevel(string? text, LogLevel expected) =>
        Assert.Equal(expected, FileLoggerOptions.ParseLevel(text));

    [Fact]
    public void Options_InvalidValues_Throw()
    {
        Assert.Throws<ArgumentException>(() => new FileLoggerOptions(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerOptions(LogsPath) { MaxFileSize = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerOptions(LogsPath) { MaxFileCount = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerOptions(LogsPath) { QueueCapacity = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerOptions(LogsPath) { RetryDelay = TimeSpan.FromSeconds(-1) });
    }

    // ILogger.Log direktno, bez proširenja sa šablonom poruke (testu ne treba [LoggerMessage]).
    private static void Write(ILogger logger, LogLevel level, string message) =>
        logger.Log(level, default, message, null, static (state, _) => state);

    private FileLoggerFactory CreateFactory(FileLoggerOptions? options = null) =>
        new(options ?? new FileLoggerOptions(LogsPath), _time);
}
