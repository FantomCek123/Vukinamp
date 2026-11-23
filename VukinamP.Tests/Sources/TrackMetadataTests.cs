using System.Collections.Concurrent;
using VukinamP.Core.Media;
using VukinamP.Core.Metadata;
using VukinamP.Core.Tracks;
using VukinamP.Sources.Metadata;
using VukinamP.Tests.Audio;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

public sealed class TrackMetadataTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    [Fact]
    public void ApplyTo_FillsKnownFields_KeepsExistingWhenUnknown()
    {
        var track = Song("a") with { Title = "From M3U", Duration = TimeSpan.FromSeconds(10) };

        var updated = new TrackMetadata { Artist = " Artist ", Duration = TimeSpan.FromMinutes(3) }.ApplyTo(track);

        Assert.Equal("From M3U", updated.Title);
        Assert.Equal("Artist", updated.Artist);
        Assert.Equal(TimeSpan.FromMinutes(3), updated.Duration);
        Assert.Equal(track.Id, updated.Id);
    }

    [Fact]
    public void Duration_ZeroOrNegative_IsUnknown()
    {
        Assert.Null(new TrackMetadata { Duration = TimeSpan.Zero }.Duration);
        Assert.Null(new TrackMetadata { Duration = TimeSpan.FromSeconds(-1) }.Duration);
    }

    [Fact]
    public void TagLibReader_Wav_ReadsDuration()
    {
        var path = _directory.Combine("tone.wav");
        AudioTestFiles.WriteWav(path);

        var metadata = TagLibMetadataReader.Instance.Read(path);

        Assert.NotNull(metadata);
        Assert.InRange(metadata.Duration!.Value.TotalSeconds, 0.9, 1.1);
    }

    [Fact]
    public void TagLibReader_MissingOrUnsupported_ReturnsNull()
    {
        File.WriteAllText(_directory.Combine("garbage.txt"), "not audio");

        Assert.Null(TagLibMetadataReader.Instance.Read(_directory.Combine("missing.mp3")));
        Assert.Null(TagLibMetadataReader.Instance.Read(_directory.Combine("garbage.txt")));
    }

    [Fact]
    public async Task Loader_ReadsLocalTracks_AndReportsOnlyChanged()
    {
        var reader = new FakeReader(path => path.Contains("tagged", StringComparison.Ordinal)
            ? new TrackMetadata { Title = "Title", Duration = TimeSpan.FromMinutes(2) }
            : null);
        var delivered = new ConcurrentQueue<Track>();
        await using var loader = new TrackMetadataLoader(reader, batch => batch.ToList().ForEach(delivered.Enqueue));

        loader.Enqueue([Song("tagged"), Song("plain"), new Track(YouTubeLocation.FromVideoId("dQw4w9WgXcQ"))]);
        await loader.WhenIdleAsync();

        var track = Assert.Single(delivered);
        Assert.Equal("Title", track.Title);
        Assert.Equal(2, reader.Reads.Count);
    }

    [Fact]
    public async Task Loader_SameTrackTwiceWhilePending_IsReadOnce()
    {
        using var gate = new ManualResetEventSlim();
        var reader = new FakeReader(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(5));
            return new TrackMetadata { Title = "T" };
        });
        await using var loader = new TrackMetadataLoader(reader, _ => { });
        var song = Song("a");

        loader.Enqueue([song]);
        loader.Enqueue([song]);
        gate.Set();
        await loader.WhenIdleAsync();

        Assert.Single(reader.Reads);
    }

    [Fact]
    public async Task Loader_LargeInput_IsDeliveredInBatches()
    {
        var reader = new FakeReader(_ => new TrackMetadata { Title = "T" });
        var batches = new ConcurrentQueue<int>();
        await using var loader = new TrackMetadataLoader(reader, batch => batches.Enqueue(batch.Count));

        loader.Enqueue(Enumerable.Range(0, 250).Select(i => Song($"s{i}")));
        await loader.WhenIdleAsync();

        Assert.Equal(250, batches.Sum());
        Assert.All(batches, count => Assert.InRange(count, 1, TrackMetadataLoader.MaxBatchSize));
    }

    [Fact]
    public async Task Loader_EnqueueMissing_ReadsOnlyTracksWithoutDuration()
    {
        var reader = new FakeReader(_ => new TrackMetadata { Title = "T", Duration = TimeSpan.FromMinutes(1) });
        await using var loader = new TrackMetadataLoader(reader, _ => { });
        var known = Song("known") with { Title = "From M3U", Duration = TimeSpan.FromMinutes(3) };
        var untagged = Song("untagged") with { Duration = TimeSpan.FromMinutes(2) };
        var missing = Song("missing") with { Title = "Title only" };

        loader.EnqueueMissing([known, untagged, missing]);
        await loader.WhenIdleAsync();

        Assert.Equal([((LocalFileLocation)missing.Location).Path], reader.Reads);
        Assert.False(TrackMetadataLoader.IsMissing(untagged));
        Assert.True(TrackMetadataLoader.IsMissing(missing));
    }

    private sealed class FakeReader(Func<string, TrackMetadata?> read) : ITrackMetadataReader
    {
        public ConcurrentQueue<string> Reads { get; } = new();

        public TrackMetadata? Read(string path)
        {
            Reads.Enqueue(path);
            return read(path);
        }
    }
}
