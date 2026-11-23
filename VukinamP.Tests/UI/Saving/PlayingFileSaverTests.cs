using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Tests.Settings;
using VukinamP.UI.Saving;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Saving;

public sealed class PlayingFileSaverTests : IAsyncDisposable
{
    private const string VideoId = "dQw4w9WgXcQ";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "VukinamP.Tests", "Saver", Guid.NewGuid().ToString("N"));
    private readonly SettingsService _settings = new(new SettingsCatalog(UiSettings.All), new FakeSettingsStore(), new FakeTimeProvider());
    private readonly List<string> _notices = [];
    private readonly List<(SavableFile File, string Folder)> _asked = [];
    private readonly string _source;
    private string? _chosenPath;

    public PlayingFileSaverTests()
    {
        Directory.CreateDirectory(_root);
        _source = Path.Combine(_root, "Spot.mp4");
        File.WriteAllBytes(_source, [1, 2, 3]);
    }

    public async ValueTask DisposeAsync()
    {
        await _settings.DisposeAsync();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void AskWhere_IsTheDefault_AndFoldersAreOffUntilChosen()
    {
        Assert.Equal(SaveFileMode.AskWhere, _settings.GetValue(SaveFileModeSetting.Instance));
        Assert.False(_settings.IsEnabled(SaveFoldersSetting.Instance));

        _settings.Set(SaveFileModeSetting.Instance, SaveFileMode.PresetFolders);

        Assert.True(_settings.IsEnabled(SaveFoldersSetting.Instance));
    }

    [Fact]
    public async Task AskWhere_CopiesToChosenPath()
    {
        _chosenPath = Path.Combine(_root, "Izabrano", "Moj spot.mp4");
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);

        var asked = Assert.Single(_asked);
        Assert.Equal("Spot.mp4", asked.File.FileName);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(_chosenPath));
        Assert.Equal(["Saving: Spot.mp4…", "Saved: Spot.mp4"], _notices);
        Assert.False(saver.IsSaving);
    }

    [Fact]
    public async Task AskWhere_Cancelled_SavesNothing()
    {
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);

        Assert.Single(_asked);
        Assert.Empty(_notices);
    }

    [Fact]
    public async Task AskWhere_NextTime_StartsInLastFolder()
    {
        var folder = Path.Combine(_root, "Poslednji");
        Directory.CreateDirectory(folder);
        _chosenPath = Path.Combine(folder, "Spot.mp4");
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);
        await saver.SaveAsync(owner: null);

        Assert.Equal(folder, _asked[1].Folder);
    }

    [Fact]
    public async Task PresetFolders_CopiesToEveryFolder_WithoutAsking()
    {
        var first = Path.Combine(_root, "Prvi");
        var second = Path.Combine(_root, "Drugi", "Novi");
        _settings.Set(SaveFileModeSetting.Instance, SaveFileMode.PresetFolders);
        _settings.Set(SaveFoldersSetting.Instance, FolderList.From([first, second]));
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);

        Assert.Empty(_asked);
        Assert.True(File.Exists(Path.Combine(first, "Spot.mp4")));
        Assert.True(File.Exists(Path.Combine(second, "Spot.mp4")));
        Assert.Equal("Saved to 2 folders: Spot.mp4", _notices[^1]);

        await saver.SaveAsync(owner: null);

        Assert.Equal("Already saved: Spot.mp4", _notices[^1]);
    }

    [Fact]
    public async Task PresetFolders_WithoutFolders_Asks()
    {
        _settings.Set(SaveFileModeSetting.Instance, SaveFileMode.PresetFolders);
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);

        Assert.Single(_asked);
    }

    [Fact]
    public async Task PresetFolders_OneFails_SaysHowMany()
    {
        var blocked = Path.Combine(_root, "fajl");
        File.WriteAllText(blocked, "x");
        _settings.Set(SaveFileModeSetting.Instance, SaveFileMode.PresetFolders);
        _settings.Set(SaveFoldersSetting.Instance, FolderList.From([Path.Combine(_root, "Dobar"), blocked]));
        var saver = CreateSaver(LocalTrack(_source));

        await saver.SaveAsync(owner: null);

        Assert.Equal("Saved to 1 of 2 folders: Spot.mp4", _notices[^1]);
    }

    [Fact]
    public async Task NothingPlaying_SaysSo()
    {
        var saver = CreateSaver(track: null);

        await saver.SaveAsync(owner: null);

        Assert.Equal([SaveFileText.NothingPlaying], _notices);
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task MissingLocalFile_SaysSo()
    {
        var saver = CreateSaver(LocalTrack(Path.Combine(_root, "obrisan.mp3")));

        await saver.SaveAsync(owner: null);

        Assert.Equal([SaveFileText.FileMissing], _notices);
    }

    [Fact]
    public async Task YouTubeNotDownloaded_SaysSo()
    {
        var saver = CreateSaver(YouTubeTrack());

        await saver.SaveAsync(owner: null);

        Assert.Equal([SaveFileText.NotDownloaded], _notices);
    }

    [Fact]
    public void Locator_YouTube_UsesCachedFile_WithArtistAndTitle()
    {
        var cached = Path.Combine(_root, "yt-" + VideoId + ".m4a");
        File.WriteAllBytes(cached, [4]);
        var locator = new SavableFileLocator(id => Path.Combine(_root, "yt-" + id + ".m4a"));

        var file = locator.Find(YouTubeTrack() with { Artist = "AC/DC", Title = "T.N.T." });

        Assert.NotNull(file);
        Assert.Equal(cached, file.SourcePath);
        Assert.Equal("AC_DC - T.N.T.m4a", file.FileName);
    }

    [Fact]
    public void Locator_YouTubeWithoutCache_HasNoFile() =>
        Assert.Null(new SavableFileLocator(youTubeAudioPath: null).Find(YouTubeTrack()));

    [Fact]
    public void Text_DialogFilter_UsesExtension()
    {
        Assert.Equal("MP4 file|*.mp4|All files|*.*", SaveFileText.GetDialogFilter("Spot.mp4"));
        Assert.Equal("All files|*.*", SaveFileText.GetDialogFilter("bez nastavka"));
    }

    private static Track LocalTrack(string path) => new(LocalFileLocation.FromPath(path)) { Artist = "Izvođač", Title = "Spot" };

    private static Track YouTubeTrack() => new(YouTubeLocation.FromVideoId(VideoId)) { Artist = "Izvođač", Title = "Pesma" };

    private PlayingFileSaver CreateSaver(Track? track)
    {
        var player = new RecordingPlayer(new PlayerSnapshot
        {
            Status = PlayerStatus.Playing,
            Track = track,
            Queue = PlayQueue.Empty,
            Playlists = PlaylistSet.Empty,
            Transition = new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []),
        });

        return new PlayingFileSaver(
            player,
            _settings,
            new SavableFileLocator(id => Path.Combine(_root, "yt-" + id + ".m4a")),
            _notices.Add,
            (_, file, folder) =>
            {
                _asked.Add((file, folder));
                return _chosenPath;
            });
    }
}
