using VuknamP.Infrastructure.Session;
using VuknamP.Playback.Session;

namespace VuknamP.Tests.Infrastructure;

/// <summary>Raspored prozora u <c>session.json</c>: upis, čitanje, stariji fajl i neispravne vrednosti.</summary>
public sealed class SessionWindowLayoutTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string SessionPath => _directory.Combine("data", "session.json");

    [Fact]
    public async Task SaveThenLoad_RestoresWholeLayout()
    {
        var windows = new WindowLayout
        {
            PlaylistVisible = true,
            DoubleSize = false,
            MainLocation = new WindowPoint(-1500, 120),
            PlaylistLocation = new WindowPoint(-1500, 236),
            PlaylistSize = new WindowSize(320, 400),
            PreferencesLocation = new WindowPoint(300, 200),
            TransitionLocation = new WindowPoint(2200, 50),
            SearchLocation = new WindowPoint(100, 80),
            SearchSize = new WindowSize(980, 640),
            VideoVisible = true,
            VideoClosed = true,
            VideoLocation = new WindowPoint(1200, 90),
            VideoSize = new WindowSize(640, 388),
            VisualizationVisible = true,
            VisualizationLocation = new WindowPoint(700, 300),
            VisualizationSize = new WindowSize(800, 450),
        };
        using var store = CreateStore();

        await store.SaveAsync(PlaybackSessionState.Initial with { Windows = windows });
        var result = await store.LoadAsync();

        Assert.Equal(windows, result.State.Windows);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Default_RoundTrips()
    {
        using var store = CreateStore();

        await store.SaveAsync(PlaybackSessionState.Initial);

        Assert.Equal(WindowLayout.Default, (await store.LoadAsync()).State.Windows);
    }

    [Fact]
    public async Task OlderFile_OnlyPlaylistVisible_RestDefaultWithoutIssues()
    {
        await WriteRawAsync("""{ "version": 1, "windows": { "playlistVisible": true } }""");
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(WindowLayout.Default with { PlaylistVisible = true }, result.State.Windows);
        Assert.True(result.State.Windows.DoubleSize);
        Assert.False(result.State.Windows.VideoVisible);
        Assert.False(result.State.Windows.VideoClosed);
        Assert.Null(result.State.Windows.VideoLocation);
        Assert.False(result.State.Windows.VisualizationVisible);
        Assert.Null(result.State.Windows.VisualizationSize);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task InvalidVideoWindowSize_DroppedWithIssue_RestKept()
    {
        await WriteRawAsync("""
            { "version": 1, "windows": { "videoVisible": true, "video": { "x": -1500, "y": 40 }, "videoSize": { "width": 0, "height": 300 } } }
            """);
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.True(result.State.Windows.VideoVisible);
        Assert.Equal(new WindowPoint(-1500, 40), result.State.Windows.VideoLocation);
        Assert.Null(result.State.Windows.VideoSize);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task InvalidValues_DroppedWithIssues_RestKept()
    {
        await WriteRawAsync("""
            {
              "version": 1,
              "windows": {
                "doubleSize": false,
                "main": { "x": 5000000, "y": 0 },
                "playlist": { "x": 10, "y": 20 },
                "playlistSize": { "width": 0, "height": 400 },
                "preferences": { "x": 1, "y": -2000000 }
              }
            }
            """);
        using var store = CreateStore();

        var result = await store.LoadAsync();
        var windows = result.State.Windows;

        Assert.False(windows.DoubleSize);
        Assert.Null(windows.MainLocation);
        Assert.Equal(new WindowPoint(10, 20), windows.PlaylistLocation);
        Assert.Null(windows.PlaylistSize);
        Assert.Null(windows.PreferencesLocation);
        Assert.Equal(3, result.Issues.Length);
    }

    [Fact]
    public async Task InvalidSearchWindowSize_DroppedWithIssue_LocationKept()
    {
        await WriteRawAsync("""
            { "version": 1, "windows": { "search": { "x": 40, "y": 50 }, "searchSize": { "width": 900, "height": -1 } } }
            """);
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(new WindowPoint(40, 50), result.State.Windows.SearchLocation);
        Assert.Null(result.State.Windows.SearchSize);
        Assert.Single(result.Issues);
    }

    private JsonSessionStore CreateStore() => new(SessionPath, SessionLocationCodecs.CreateDefault());

    private async Task WriteRawAsync(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)!);
        await File.WriteAllTextAsync(SessionPath, json);
    }
}
