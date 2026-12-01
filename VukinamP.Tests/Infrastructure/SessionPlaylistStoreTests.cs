using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Infrastructure.Session;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;

namespace VukinamP.Tests.Infrastructure;

public sealed class SessionPlaylistStoreTests : IDisposable
{
    private const string BackupSuffix = ".bak";

    private static readonly Track Song = new(LocalFileLocation.FromPath(@"C:\Music\Rock\Song One.mp3"))
    {
        Title = "Prva",
        Artist = "Izvođač",
        Duration = TimeSpan.FromSeconds(215),
    };

    private static readonly Track Plain = new(LocalFileLocation.FromPath(@"D:\Muzika\Pesma ćšđ #2.flac"));

    private static readonly Track Video = new(YouTubeLocation.FromVideoId("dQw4w9WgXcQ"))
    {
        Title = "Video",
        Duration = TimeSpan.FromSeconds(212),
    };

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string PlaylistsPath => _directory.Combine("data", "playlists");

    private SessionPlaylistStore CreateStore() => new(PlaylistsPath, M3uLocationCodecs.CreateDefault());

    private static void AssertSamePlaylist(Playlist expected, Playlist actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Tracks.Select(track => track.Id), actual.Tracks.Select(track => track.Id));
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected.Tracks[i].Title, actual.Tracks[i].Title);
            Assert.Equal(expected.Tracks[i].Artist, actual.Tracks[i].Artist);
            Assert.Equal(expected.Tracks[i].Duration, actual.Tracks[i].Duration);
        }
    }

    [Fact]
    public async Task Write_ThenLoadInNewStore_RestoresPlaylistsInOrder()
    {
        var first = new Playlist(PlaylistId.New(), "Jutro", [Song, Plain, Video]);
        var second = new Playlist(PlaylistId.New(), "Veče", [Plain]);
        var empty = new Playlist(PlaylistId.New(), "Prazna", []);

        var files = await CreateStore().WriteAsync(new PlaylistSet([first, second, empty]), []);
        var result = await CreateStore().LoadAsync(files);

        Assert.Empty(result.Issues);
        Assert.Equal<SessionPlaylist>(files, result.Files);
        Assert.Equal(3, result.Playlists.Count);
        AssertSamePlaylist(first, result.Playlists[0]);
        AssertSamePlaylist(second, result.Playlists[1]);
        AssertSamePlaylist(empty, result.Playlists[2]);
    }

    [Fact]
    public async Task Load_FileFromMovedDataFolder_IsReadFromStoreFolder_AndNextWriteUsesNewPath()
    {
        // Sesija iz vremena starog imena pamti "...\VuknamP\playlists\<id>.m3u8", a folder je preimenovan u VukinamP.
        var playlist = new Playlist(PlaylistId.New(), "Stara", [Song, Plain]);
        var written = Assert.Single(await CreateStore().WriteAsync(new PlaylistSet([playlist]), []));
        var oldPath = Path.Combine(_directory.Combine("old-data", "playlists"), Path.GetFileName(written.FilePath));

        var store = CreateStore();
        var result = await store.LoadAsync([new SessionPlaylist(playlist.Id, oldPath)]);

        AssertSamePlaylist(playlist, Assert.Single(result.Playlists.Playlists));
        Assert.Equal(written.FilePath, Assert.Single(result.Files).FilePath);
        Assert.Contains(result.Issues, issue => issue.Contains(oldPath, StringComparison.Ordinal));

        var files = await store.WriteAsync(result.Playlists, result.Files);
        Assert.Equal(written.FilePath, Assert.Single(files).FilePath);
        Assert.False(Directory.Exists(_directory.Combine("old-data")));
    }

    [Fact]
    public async Task Load_MissingFileElsewhere_WithoutCopyInStoreFolder_IsOmitted()
    {
        var id = PlaylistId.New();

        var result = await CreateStore().LoadAsync([new SessionPlaylist(id, _directory.Combine("old-data", "playlists", id + ".m3u8"))]);

        Assert.Equal(0, result.Playlists.Count);
        Assert.Contains(result.Issues, issue => issue.Contains("izostavljena", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Write_NewPlaylist_GetsFileNamedByIdInStoreFolder()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var store = CreateStore();

        var files = await store.WriteAsync(new PlaylistSet([playlist]), []);

        var file = Assert.Single(files);
        Assert.Equal(playlist.Id, file.Id);
        Assert.Equal(Path.Combine(store.DirectoryPath, playlist.Id + ".m3u8"), file.FilePath);
        Assert.True(File.Exists(file.FilePath));
        Assert.True(store.IsManaged(file.FilePath));
    }

    [Fact]
    public async Task Write_KnownFileFromSession_IsUsed()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var known = new SessionPlaylist(playlist.Id, _directory.Combine("other", "A.m3u8"));

        var files = await CreateStore().WriteAsync(new PlaylistSet([playlist]), [known]);

        Assert.Equal<SessionPlaylist>([known], files);
        Assert.True(File.Exists(known.FilePath));
    }

    [Fact]
    public async Task Write_UnchangedPlaylist_IsNotRewritten()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var store = CreateStore();
        var file = Assert.Single(await store.WriteAsync(new PlaylistSet([playlist]), []));
        File.Delete(file.FilePath);

        await store.WriteAsync(new PlaylistSet([playlist]), [file]);
        Assert.False(File.Exists(file.FilePath));

        await store.WriteAsync(new PlaylistSet([playlist.Add(Plain)]), [file]);
        Assert.True(File.Exists(file.FilePath));
    }

    [Fact]
    public async Task Write_RenamedPlaylist_IsRewritten()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var store = CreateStore();
        var files = await store.WriteAsync(new PlaylistSet([playlist]), []);

        await store.WriteAsync(new PlaylistSet([playlist.Rename("Novo ime")]), files);
        var result = await CreateStore().LoadAsync(files);

        Assert.Equal("Novo ime", result.Playlists[0].Name);
    }

    [Fact]
    public async Task Load_ThenWriteSameInstance_DoesNotRewrite()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var files = await CreateStore().WriteAsync(new PlaylistSet([playlist]), []);
        var store = CreateStore();
        var loaded = await store.LoadAsync(files);
        File.Delete(files[0].FilePath);

        await store.WriteAsync(loaded.Playlists, loaded.Files);

        Assert.False(File.Exists(files[0].FilePath));
    }

    [Fact]
    public async Task DeleteRemoved_DeletesFileAndBackupOfRemovedPlaylist()
    {
        var kept = new Playlist(PlaylistId.New(), "A", [Song]);
        var removed = new Playlist(PlaylistId.New(), "B", [Plain]);
        var store = CreateStore();
        var files = await store.WriteAsync(new PlaylistSet([kept, removed]), []);
        await store.WriteAsync(new PlaylistSet([kept, removed.Add(Song)]), files);
        Assert.True(File.Exists(files[1].FilePath + BackupSuffix));

        store.DeleteRemoved(new PlaylistSet([kept]));

        Assert.True(File.Exists(files[0].FilePath));
        Assert.False(File.Exists(files[1].FilePath));
        Assert.False(File.Exists(files[1].FilePath + BackupSuffix));
    }

    [Fact]
    public async Task DeleteRemoved_NeverDeletesFileOutsideStoreFolder()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var external = new SessionPlaylist(playlist.Id, _directory.Combine("Moje liste", "A.m3u8"));
        var store = CreateStore();
        await store.WriteAsync(new PlaylistSet([playlist]), [external]);

        store.DeleteRemoved(PlaylistSet.Empty);

        Assert.False(store.IsManaged(external.FilePath));
        Assert.True(File.Exists(external.FilePath));
    }

    [Fact]
    public async Task Load_MissingFile_SkipsPlaylistAndReportsIt()
    {
        var present = new Playlist(PlaylistId.New(), "A", [Song]);
        var files = await CreateStore().WriteAsync(new PlaylistSet([present]), []);
        var missing = new SessionPlaylist(PlaylistId.New(), Path.Combine(PlaylistsPath, "nema.m3u8"));

        var result = await CreateStore().LoadAsync([missing, files[0]]);

        Assert.Equal([present.Id], result.Playlists.Playlists.Select(playlist => playlist.Id));
        Assert.Equal<SessionPlaylist>([files[0]], result.Files);
        Assert.Contains(result.Issues, issue => issue.Contains("nema.m3u8", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Load_MainMissing_UsesBackupAndNextWriteRestoresMain()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var store = CreateStore();
        var files = await store.WriteAsync(new PlaylistSet([playlist]), []);
        await store.WriteAsync(new PlaylistSet([playlist.Add(Plain)]), files);
        File.Delete(files[0].FilePath);

        var restarted = CreateStore();
        var result = await restarted.LoadAsync(files);

        AssertSamePlaylist(playlist, result.Playlists[0]);
        Assert.Contains(result.Issues, issue => issue.Contains(BackupSuffix, StringComparison.Ordinal));

        await restarted.WriteAsync(result.Playlists, result.Files);
        Assert.True(File.Exists(files[0].FilePath));
    }

    [Fact]
    public async Task Load_UnrecognizedLines_AreReportedAndRestLoads()
    {
        var id = PlaylistId.New();
        var path = Path.Combine(PlaylistsPath, id + ".m3u8");
        Directory.CreateDirectory(PlaylistsPath);
        await File.WriteAllTextAsync(path, "#EXTM3U\r\n#PLAYLIST:Ručna\r\nhttps://example.com/a.mp3\r\nC:\\Music\\A.mp3\r\n");

        var result = await CreateStore().LoadAsync([new SessionPlaylist(id, path)]);

        var playlist = Assert.Single(result.Playlists.Playlists);
        Assert.Equal("Ručna", playlist.Name);
        Assert.Single(playlist.Tracks);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task Load_FileWithoutName_GetsFallbackName()
    {
        var id = PlaylistId.New();
        var path = Path.Combine(PlaylistsPath, id + ".m3u8");
        Directory.CreateDirectory(PlaylistsPath);
        await File.WriteAllTextAsync(path, "C:\\Music\\A.mp3\r\n");

        var result = await CreateStore().LoadAsync([new SessionPlaylist(id, path)]);

        Assert.Equal(SessionPlaylistStore.FallbackPlaylistName, result.Playlists[0].Name);
    }

    [Fact]
    public async Task Load_SameFileTwice_KeepsOnlyFirstPlaylist()
    {
        var playlist = new Playlist(PlaylistId.New(), "A", [Song]);
        var file = Assert.Single(await CreateStore().WriteAsync(new PlaylistSet([playlist]), []));

        var result = await CreateStore().LoadAsync([file, new SessionPlaylist(PlaylistId.New(), file.FilePath)]);

        Assert.Equal([playlist.Id], result.Playlists.Playlists.Select(item => item.Id));
        Assert.Single(result.Issues);
    }

    [Fact]
    public void Constructor_RelativePath_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SessionPlaylistStore("playlists", M3uLocationCodecs.CreateDefault()));
    }
}
