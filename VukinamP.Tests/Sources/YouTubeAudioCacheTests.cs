using Microsoft.Extensions.Time.Testing;
using VukinamP.Sources.YouTube;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

/// <summary>Keš YouTube pesama: imena koja razlikuju velika slova, brisanje najduže nekorišćenih, zaštita i ostaci.</summary>
public sealed class YouTubeAudioCacheTests : IDisposable
{
    private const int FileSize = 1000;

    private readonly TempDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly YouTubeAudioCache _cache;

    public YouTubeAudioCacheTests()
    {
        _cache = new YouTubeAudioCache(_directory.Path, _time);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Path_DiffersForIdsThatDifferOnlyInCase()
    {
        var lower = _cache.GetPath("abcdefghijk");
        var upper = _cache.GetPath("ABCDEFGHIJK");

        Assert.NotEqual(lower, upper, StringComparer.OrdinalIgnoreCase);
        Assert.StartsWith(YouTubeAudioCache.FilePrefix, Path.GetFileName(lower), StringComparison.Ordinal);
        Assert.EndsWith(YouTubeAudioCache.AudioExtension, lower, StringComparison.Ordinal);
        Assert.Equal(_directory.Path, Path.GetDirectoryName(lower));
    }

    [Fact]
    public void Trim_DeletesLeastRecentlyUsedUntilUnderLimit()
    {
        var oldest = CreateAudio("aaaaaaaaaaa", ageHours: 30);
        var middle = CreateAudio("bbbbbbbbbbb", ageHours: 20);
        var newest = CreateAudio("ccccccccccc", ageHours: 10);

        var deleted = _cache.Trim(2 * FileSize, []);

        Assert.Equal(1, deleted);
        Assert.False(File.Exists(oldest));
        Assert.True(File.Exists(middle));
        Assert.True(File.Exists(newest));
        Assert.Equal(2 * FileSize, _cache.GetSize());
    }

    [Fact]
    public void Trim_SkipsProtected()
    {
        var oldest = CreateAudio("aaaaaaaaaaa", ageHours: 30);
        var middle = CreateAudio("bbbbbbbbbbb", ageHours: 20);

        _cache.Trim(FileSize, [oldest]);

        Assert.True(File.Exists(oldest));
        Assert.False(File.Exists(middle));
    }

    [Fact]
    public void Trim_SkipsOpenFile()
    {
        var oldest = CreateAudio("aaaaaaaaaaa", ageHours: 30);
        var middle = CreateAudio("bbbbbbbbbbb", ageHours: 20);

        using (File.Open(oldest, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            _cache.Trim(FileSize, []);
        }

        Assert.True(File.Exists(oldest));
        Assert.False(File.Exists(middle));
    }

    [Fact]
    public void Touch_MakesFileRecentlyUsed()
    {
        var first = CreateAudio("aaaaaaaaaaa", ageHours: 30);
        var second = CreateAudio("bbbbbbbbbbb", ageHours: 20);

        _cache.Touch(first);
        _cache.Trim(FileSize, []);

        Assert.True(File.Exists(first));
        Assert.False(File.Exists(second));
    }

    [Fact]
    public void Trim_DeletesOnlyStalePartials_AndLeavesOtherFiles()
    {
        var stale = CreateFile("yt-6161.m4a.part", ageHours: 2);
        var fresh = CreateFile("yt-6262.m4a.part", ageHours: 0);
        var foreign = CreateFile("notes.txt", ageHours: 100);

        _cache.Trim(long.MaxValue, []);

        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(fresh));
        Assert.True(File.Exists(foreign));
    }

    [Fact]
    public void Trim_MissingFolder_DoesNothing()
    {
        var cache = new YouTubeAudioCache(_directory.Combine("missing"), _time);

        Assert.Equal(0, cache.Trim(0, []));
    }

    private string CreateAudio(string videoId, int ageHours)
    {
        var path = _cache.GetPath(videoId);
        return CreateFile(Path.GetFileName(path), ageHours);
    }

    private string CreateFile(string name, int ageHours)
    {
        var path = _directory.Combine(name);
        File.WriteAllBytes(path, new byte[FileSize]);
        File.SetLastWriteTimeUtc(path, _time.GetUtcNow().UtcDateTime - TimeSpan.FromHours(ageHours));
        return path;
    }
}
