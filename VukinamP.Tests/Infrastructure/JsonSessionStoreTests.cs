using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Infrastructure.Session;
using VukinamP.Playback.History;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Queueing;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Transitions;

namespace VukinamP.Tests.Infrastructure;

public sealed class JsonSessionStoreTests : IDisposable
{
    private const string SessionFileName = "session.json";
    private const string CorruptContent = "{ \"version\": 1, \"playlists\": [";

    private static readonly Track LocalA1 = new(LocalFileLocation.FromPath(@"C:\Music\Rock\Song One.MP3"))
    {
        Title = "Prva",
        Artist = "Izvođač",
        Duration = TimeSpan.FromSeconds(215),
    };

    private static readonly Track LocalA2 = new(LocalFileLocation.FromPath(@"C:\Music\Rock\Song Two.mp3"));
    private static readonly Track LocalB1 = new(LocalFileLocation.FromPath(@"D:\Muzika\Pesma ćšđ.flac"));

    private static readonly Track YouTube = new(YouTubeLocation.FromVideoId("dQw4w9WgXcQ"))
    {
        Title = "Video",
        Duration = TimeSpan.FromSeconds(212),
    };

    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string SessionPath => _directory.Combine("data", SessionFileName);

    private JsonSessionStore CreateStore(IEnumerable<ISessionLocationCodec>? codecs = null) =>
        new(SessionPath, codecs ?? SessionLocationCodecs.CreateDefault());

    private static (PlaybackSessionState State, Playlist A, Playlist B) RichState()
    {
        var a = new Playlist(PlaylistId.New(), "A", [LocalA1, LocalA2, YouTube]);
        var b = new Playlist(PlaylistId.New(), "B", [LocalB1, LocalA1]);
        var set = new PlaylistSet([a, b]);

        var cycles = PlaybackCycles.Empty
            .MarkPlayed(LocalA1.Id, set, a.Id)
            .MarkPlayed(LocalB1.Id, set, b.Id)
            .MarkPlayed(LocalA2.Id, set, a.Id);

        var selection = TrackSelectionState.Empty with
        {
            Queue = new PlayQueue([YouTube, LocalB1]),
            History = new PlaybackHistory([LocalA1, LocalB1, LocalA2], position: 1),
            Cycles = cycles,
            Credits = new PlaylistCredits([new(a.Id, 0.25), new(b.Id, -0.25)]),
        };

        var state = PlaybackSessionState.Initial with
        {
            Playlists =
            [
                new SessionPlaylist(a.Id, @"C:\Playlists\A.m3u8"),
                new SessionPlaylist(b.Id, @"C:\Playlists\B.m3u8"),
            ],
            Transition = new TransitionClockState { Elapsed = new TimeSpan(0, 0, 23, 12, 500), IsPaused = true, IsEnabled = false },
            Modes = new PlaybackModes(Shuffle: true, Repeat: false),
            Selection = selection,
            ResumePosition = TimeSpan.FromSeconds(83.25),
        };

        return (state, a, b);
    }

    private static void AssertSameTrack(Track expected, Track actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Artist, actual.Artist);
        Assert.Equal(expected.Duration, actual.Duration);
        Assert.Equal(expected.Location.GetType(), actual.Location.GetType());
    }

    private async Task WriteRawAsync(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)!);
        await File.WriteAllTextAsync(SessionPath, json);
    }

    private static string Json(string text) => text.Replace('\'', '"');

    [Fact]
    public async Task Load_NoFile_ReturnsInitialWithoutIssues()
    {
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Initial, result.Source);
        Assert.Same(PlaybackSessionState.Initial, result.State);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task SaveThenLoad_RestoresEverything()
    {
        var (state, a, b) = RichState();
        using var store = CreateStore();

        await store.SaveAsync(state);
        var result = await store.LoadAsync();
        var loaded = result.State;

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Empty(result.Issues);
        Assert.Equal<SessionPlaylist>(state.Playlists, loaded.Playlists);
        Assert.Equal(state.Transition, loaded.Transition);
        Assert.Equal(state.Modes, loaded.Modes);
        Assert.Equal(state.ResumePosition, loaded.ResumePosition);

        var expected = state.Selection;
        var actual = loaded.Selection;

        Assert.Equal(expected.Queue.Count, actual.Queue.Count);
        for (var i = 0; i < expected.Queue.Count; i++)
        {
            AssertSameTrack(expected.Queue.Tracks[i], actual.Queue.Tracks[i]);
        }

        Assert.Equal(expected.History.Position, actual.History.Position);
        Assert.Equal(expected.History.Count, actual.History.Count);
        for (var i = 0; i < expected.History.Count; i++)
        {
            AssertSameTrack(expected.History.Entries[i], actual.History.Entries[i]);
        }

        foreach (var id in new[] { a.Id, b.Id })
        {
            Assert.Equal(expected.Cycles.GetCycle(id).Played, actual.Cycles.GetCycle(id).Played);
            Assert.Equal(expected.Cycles.GetCycle(id).LastPicked, actual.Cycles.GetCycle(id).LastPicked);
            Assert.Equal(expected.Credits.GetCredit(id), actual.Credits.GetCredit(id));
        }

        Assert.Equal<TrackId>(expected.Cycles.Recent.Items, actual.Cycles.Recent.Items);
    }

    [Fact]
    public async Task SaveThenLoad_LocalPathKeepsOriginalCase()
    {
        var state = PlaybackSessionState.Initial with
        {
            Selection = TrackSelectionState.Empty with { Queue = new PlayQueue([LocalA1]) },
        };
        using var store = CreateStore();

        await store.SaveAsync(state);
        var loaded = (await store.LoadAsync()).State.Selection.Queue.Tracks[0];

        Assert.Equal(@"C:\Music\Rock\Song One.MP3", ((LocalFileLocation)loaded.Location).Path);
    }

    [Fact]
    public async Task Save_WritesReadableCamelCaseJsonWithVersion()
    {
        using var store = CreateStore();

        await store.SaveAsync(RichState().State);
        var text = await File.ReadAllTextAsync(SessionPath);

        Assert.Contains("\"version\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\"resumePosition\"", text, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"yt\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("googlevideo", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_CreatesDirectory_AndLeavesNoTempFile()
    {
        using var store = CreateStore();

        await store.SaveAsync(PlaybackSessionState.Initial);
        await store.SaveAsync(RichState().State);

        Assert.True(File.Exists(store.FilePath));
        Assert.False(File.Exists(store.TempPath));
    }

    [Fact]
    public async Task SecondSave_KeepsPreviousStateAsBackup()
    {
        var first = PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(1) };
        var second = PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(2) };
        using var store = CreateStore();

        await store.SaveAsync(first);
        Assert.False(File.Exists(store.BackupPath));

        await store.SaveAsync(second);
        File.Delete(store.FilePath);
        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Backup, result.Source);
        Assert.Equal(first.ResumePosition, result.State.ResumePosition);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public async Task Load_CorruptMainFile_UsesBackup()
    {
        var first = PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(1) };
        using var store = CreateStore();
        await store.SaveAsync(first);
        await store.SaveAsync(PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(2) });

        await File.WriteAllTextAsync(store.FilePath, CorruptContent);
        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Backup, result.Source);
        Assert.Equal(first.ResumePosition, result.State.ResumePosition);
        Assert.Contains(result.Issues, issue => issue.Contains(store.FilePath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Load_CorruptMainAndBackup_ReturnsInitialWithIssues()
    {
        using var store = CreateStore();
        await WriteRawAsync(CorruptContent);
        await File.WriteAllTextAsync(store.BackupPath, "null");

        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Initial, result.Source);
        Assert.Same(PlaybackSessionState.Initial, result.State);
        Assert.Equal(2, result.Issues.Length);
    }

    [Fact]
    public async Task Load_LeftoverTempFileFromCrash_IsIgnored()
    {
        var saved = PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(7) };
        using var store = CreateStore();
        await store.SaveAsync(saved);

        // Pad usred upisa: privremeni fajl je prepolovljen, glavni je netaknut.
        await File.WriteAllTextAsync(store.TempPath, CorruptContent);
        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Equal(saved.ResumePosition, result.State.ResumePosition);

        await store.SaveAsync(saved with { ResumePosition = TimeSpan.FromSeconds(8) });
        Assert.False(File.Exists(store.TempPath));
    }

    [Fact]
    public async Task Load_EmptyObject_UsesDefaults()
    {
        await WriteRawAsync("{}");
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Equal(PlaybackSessionState.Initial.Transition, result.State.Transition);
        Assert.True(result.State.Selection.Queue.IsEmpty);
        Assert.True(result.State.Selection.History.IsEmpty);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Load_UnknownTrackKind_IsSkipped_HistoryPositionFollowsCurrentTrack()
    {
        await WriteRawAsync(Json("""
            {
              'version': 1,
              'selection': {
                'history': {
                  'entries': [
                    { 'kind': 'file', 'location': 'C:\\Music\\a.mp3' },
                    { 'kind': 'spotify', 'location': 'abc' },
                    { 'kind': 'file', 'location': 'C:\\Music\\c.mp3' }
                  ],
                  'position': 2
                }
              }
            }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();
        var history = result.State.Selection.History;

        Assert.Equal(2, history.Count);
        Assert.Equal("c", history.Current!.DisplayTitle);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task Load_SkippedCurrentTrack_FallsBackToTrackBeforeIt()
    {
        await WriteRawAsync(Json("""
            {
              'selection': {
                'history': {
                  'entries': [
                    { 'kind': 'file', 'location': 'C:\\Music\\a.mp3' },
                    { 'kind': 'file', 'location': 'relativna\\b.mp3' },
                    { 'kind': 'yt', 'location': 'dQw4w9WgXcQ' }
                  ],
                  'position': 1
                }
              }
            }
            """));
        using var store = CreateStore();

        var history = (await store.LoadAsync()).State.Selection.History;

        Assert.Equal("a", history.Current!.DisplayTitle);
        Assert.True(history.CanGoForward);
    }

    [Fact]
    public async Task Load_HistoryPositionOutOfRange_UsesLastTrack()
    {
        await WriteRawAsync(Json("""
            {
              'selection': {
                'history': {
                  'entries': [
                    { 'kind': 'file', 'location': 'C:\\Music\\a.mp3' },
                    { 'kind': 'file', 'location': 'C:\\Music\\b.mp3' }
                  ],
                  'position': 9
                }
              }
            }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal("b", result.State.Selection.History.Current!.DisplayTitle);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public async Task Load_CyclesAndCreditsOfUnknownPlaylist_AreDropped()
    {
        var open = PlaylistId.New();
        var closed = PlaylistId.New();
        await WriteRawAsync(Json($$"""
            {
              'playlists': [ { 'id': '{{open}}', 'path': 'C:\\Playlists\\a.m3u8' } ],
              'selection': {
                'cycles': [
                  { 'playlistId': '{{open}}', 'played': [ 'file:c:\\music\\a.mp3' ] },
                  { 'playlistId': '{{closed}}', 'played': [ 'file:c:\\music\\b.mp3' ] }
                ],
                'credits': [
                  { 'playlistId': '{{open}}', 'credit': 0.5 },
                  { 'playlistId': '{{closed}}', 'credit': -0.5 }
                ]
              }
            }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();
        var selection = result.State.Selection;

        Assert.Single(selection.Cycles.Cycles);
        Assert.True(selection.Cycles.GetCycle(open).IsPlayed(TrackId.Parse(@"file:c:\music\a.mp3")));
        Assert.Equal(0.5, selection.Credits.GetCredit(open));
        Assert.Equal(PlaylistCredits.NoCredit, selection.Credits.GetCredit(closed));
        Assert.Equal(2, result.Issues.Length);
    }

    [Fact]
    public async Task Load_InvalidEntries_AreSkipped_RestIsLoaded()
    {
        var good = PlaylistId.New();
        await WriteRawAsync(Json($$"""
            {
              'playlists': [
                { 'id': 'nije-guid', 'path': 'C:\\Playlists\\x.m3u8' },
                { 'id': '{{good}}', 'path': 'relativna.m3u8' },
                { 'id': '{{good}}', 'path': 'C:\\Playlists\\a.m3u8' },
                { 'id': '{{good}}', 'path': 'C:\\Playlists\\dupla.m3u8' }
              ],
              'selection': {
                'recent': [ 'file:c:\\music\\a.mp3', 'bez-seme', '' ],
                'queue': [ { 'kind': 'yt', 'location': 'kratak' }, { 'kind': 'yt', 'location': 'dQw4w9WgXcQ' } ]
              },
              'modes': { 'shuffle': true, 'repeat': true }
            }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();
        var state = result.State;

        Assert.Equal<SessionPlaylist>([new SessionPlaylist(good, @"C:\Playlists\a.m3u8")], state.Playlists);
        Assert.Single(state.Selection.Cycles.Recent.Items);
        Assert.Single(state.Selection.Queue.Tracks);
        Assert.Equal(new PlaybackModes(Shuffle: true, Repeat: true), state.Modes);
        Assert.Equal(6, result.Issues.Length);
    }

    [Fact]
    public async Task Load_NegativeTimes_AreReplacedWithZero()
    {
        await WriteRawAsync(Json("""
            {
              'transition': { 'elapsed': '-00:05:00', 'isPaused': true },
              'resumePosition': '-00:00:10',
              'selection': { 'queue': [ { 'kind': 'file', 'location': 'C:\\a.mp3', 'duration': '-00:00:01' } ] }
            }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(TimeSpan.Zero, result.State.Transition.Elapsed);
        Assert.True(result.State.Transition.IsPaused);
        Assert.Equal(TimeSpan.Zero, result.State.ResumePosition);
        Assert.Null(result.State.Selection.Queue.Tracks[0].Duration);
        Assert.Equal(2, result.Issues.Length);
    }

    [Fact]
    public async Task Load_NewerFormatVersion_ReadsKnownFields()
    {
        await WriteRawAsync(Json("""
            { 'version': 99, 'resumePosition': '00:00:05', 'novoPolje': { 'x': 1 } }
            """));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Equal(TimeSpan.FromSeconds(5), result.State.ResumePosition);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task Save_TrackWithoutCodec_IsOmitted()
    {
        var state = PlaybackSessionState.Initial with
        {
            Selection = TrackSelectionState.Empty with
            {
                Queue = new PlayQueue([LocalA1, YouTube]),
                History = new PlaybackHistory([YouTube, LocalA1], position: 1),
            },
        };
        using var store = CreateStore([new YouTubeSessionCodec()]);

        await store.SaveAsync(state);
        var loaded = (await store.LoadAsync()).State.Selection;

        Assert.Equal<Track>([YouTube], loaded.Queue.Tracks);
        Assert.Equal(1, loaded.History.Count);
        Assert.Equal(YouTube.Id, loaded.History.Current!.Id);
    }

    [Fact]
    public async Task ConcurrentSaves_FileStaysReadable()
    {
        using var store = CreateStore();
        var states = Enumerable.Range(1, 20)
            .Select(i => PlaybackSessionState.Initial with { ResumePosition = TimeSpan.FromSeconds(i) })
            .ToList();

        await Task.WhenAll(states.Select(state => Task.Run(() => store.SaveAsync(state))));
        var result = await store.LoadAsync();

        Assert.Equal(SessionLoadSource.Main, result.Source);
        Assert.Contains(result.State.ResumePosition, states.Select(state => state.ResumePosition));
    }

    [Fact]
    public async Task SaveThenLoad_RestoresVolumeBalanceAndWindows()
    {
        var state = RichState().State with
        {
            Volume = 0.35f,
            Balance = -0.5f,
            Windows = new WindowLayout { PlaylistVisible = true },
        };
        using var store = CreateStore();
        await store.SaveAsync(state);

        var result = await CreateStore().LoadAsync();

        Assert.Equal(0.35f, result.State.Volume);
        Assert.Equal(-0.5f, result.State.Balance);
        Assert.True(result.State.Windows.PlaylistVisible);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Load_OlderFileWithoutVolume_UsesDefaultsWithoutIssues()
    {
        await WriteRawAsync("{ 'version': 1, 'resumePosition': '00:00:10' }".Replace('\'', '"'));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(PlaybackSessionState.DefaultVolume, result.State.Volume);
        Assert.Equal(PlaybackSessionState.DefaultBalance, result.State.Balance);
        Assert.Equal(WindowLayout.Default, result.State.Windows);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task SaveThenLoad_RestoresMute()
    {
        using var store = CreateStore();
        await store.SaveAsync(RichState().State with { Muted = true, Volume = 0.7f });

        var result = await CreateStore().LoadAsync();

        Assert.True(result.State.Muted);
        Assert.Equal(0.7f, result.State.Volume);
        Assert.Contains("\"muted\": true", await File.ReadAllTextAsync(SessionPath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Load_OlderFileWithoutMute_IsNotMuted()
    {
        await WriteRawAsync("{ 'version': 1, 'volume': 0.5 }".Replace('\'', '"'));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.False(result.State.Muted);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task Load_VolumeOrBalanceOutOfRange_UsesDefaultAndReportsIt()
    {
        await WriteRawAsync("{ 'version': 1, 'volume': 3.5, 'balance': -2 }".Replace('\'', '"'));
        using var store = CreateStore();

        var result = await store.LoadAsync();

        Assert.Equal(PlaybackSessionState.DefaultVolume, result.State.Volume);
        Assert.Equal(PlaybackSessionState.DefaultBalance, result.State.Balance);
        Assert.Equal(2, result.Issues.Length);
    }

    [Fact]
    public void Constructor_RelativePath_Throws()
    {
        Assert.Throws<ArgumentException>(() => new JsonSessionStore(SessionFileName, SessionLocationCodecs.CreateDefault()));
    }

    [Fact]
    public void Constructor_DuplicateCodecKinds_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new JsonSessionStore(SessionPath, [new YouTubeSessionCodec(), new YouTubeSessionCodec()]));
    }

    [Fact]
    public void Constructor_NoCodecs_Throws()
    {
        Assert.Throws<ArgumentException>(() => new JsonSessionStore(SessionPath, []));
    }
}
