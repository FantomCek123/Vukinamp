using VukinamP.Core.Media;
using VukinamP.Core.Settings;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Player;
using VukinamP.Sources.Subtitles;
using VukinamP.Tests.Infrastructure;
using VukinamP.Tests.Sources.Subtitles;
using VukinamP.UI.Settings;
using VukinamP.UI.VideoWindow;
using VukinamP.Video.Subtitles;

namespace VukinamP.Tests.UI.VideoWindow;

/// <summary>Titlovi u prozoru "Video" (zahtev korisnika posle koraka 34).</summary>
public sealed partial class VideoPresenterTests
{
    // Vreme slike je pozicija minus kašnjenje izlaza (105 ms): pozicija 1105 ms je slika u 1,0 s.
    private const string FilmSubtitles = """
        1
        00:00:00,500 --> 00:00:02,000
        Prvi titl

        2
        00:00:02,500 --> 00:00:04,000
        <i>Drugi</i> titl
        """;

    private const string OtherSubtitles = """
        1
        00:00:00,000 --> 00:00:10,000
        Drugi fajl
        """;

    [Fact]
    public void SubtitlesNextToVideo_LoadByThemselves_AndFollowThePicture()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Film.srt"), FilmSubtitles);
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Subtitle == "Prvi titl");
            Assert.Equal(folder.Combine("Film.srt"), scope.Presenter.SubtitlePath);

            // Između titlova nema teksta; oznake formata su uklonjene.
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(2305)));
            WaitUntil(() => scope.Form.Subtitle is null);
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(3105)));
            WaitUntil(() => scope.Form.Subtitle == "Drugi titl");
        });
    }

    [Fact]
    public void SubtitleDelay_MovesSubtitles_ByTheStep_AndResets()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Film.srt"), FilmSubtitles);
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Settings.Set(SubtitleDelayStepSetting.Instance, 200);
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(2705)));
            WaitUntil(() => scope.Form.Subtitle == "Drugi titl");

            // Slika u 2,6 s; titlovi 200 ms kasnije: drugi titl (od 2,5 s) se vidi tek od 2,7 s.
            Assert.Equal("Subtitle delay: +200 ms", scope.Presenter.StepSubtitleDelay(1));
            WaitUntil(() => scope.Form.Subtitle is null);
            Assert.Equal(200, scope.Presenter.SubtitleDelayMilliseconds);

            // Dva koraka unazad: titlovi 200 ms ranije, pa se drugi titl opet vidi.
            Assert.Equal("Subtitle delay: 0 ms", scope.Presenter.StepSubtitleDelay(-1));
            Assert.Equal("Subtitle delay: −200 ms", scope.Presenter.StepSubtitleDelay(-1));
            WaitUntil(() => scope.Form.Subtitle == "Drugi titl");

            Assert.Equal("Subtitle delay: 0 ms", scope.Presenter.StepSubtitleDelay(0));
            Assert.Equal(0, scope.Presenter.SubtitleDelayMilliseconds);
        });
    }

    [Fact]
    public void ShowSubtitlesOff_HidesThem_AndOnShowsThemAgain()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Film.srt"), FilmSubtitles);
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Subtitle == "Prvi titl");

            scope.Presenter.ToggleSubtitles();
            Assert.False(scope.Settings.GetValue(ShowSubtitlesSetting.Instance));
            WaitUntil(() => scope.Form.Subtitle is null);

            scope.Presenter.ToggleSubtitles();
            WaitUntil(() => scope.Form.Subtitle == "Prvi titl");
        });
    }

    [Fact]
    public void LoadedFile_IsUsedForThatVideo_AlsoWhenItIsPlayedAgain()
    {
        using var folder = new TempDirectory();
        var other = folder.Combine("Neki drugi naziv.srt");
        File.WriteAllText(other, OtherSubtitles);
        var film = FileTrack(folder.Combine("Film.mp4"));
        var second = FileTrack(folder.Combine("Drugi.mp4"));

        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Presenter.Decoder is not null);
            Pump(TimeSpan.FromMilliseconds(100));
            Assert.Null(scope.Presenter.SubtitlePath);

            var loading = scope.Presenter.LoadSubtitlesAsync(other);
            WaitUntil(() => loading.IsCompleted);
            Assert.True(loading.Result);
            WaitUntil(() => scope.Form.Subtitle == "Drugi fajl");
            Assert.Equal("Subtitles: Neki drugi naziv.srt", scope.Form.OsdMessage);

            // Drugi video nema titlove; posle njega isti film opet ima izabrani fajl.
            scope.Player.SetSnapshot(Snapshot(second, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Subtitle is null && scope.Presenter.SubtitlePath is null);
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Subtitle == "Drugi fajl");
        });
    }

    [Fact]
    public void ChosenFile_TurnsShowSubtitlesOn_ButFileNextToVideoKeepsItOff()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Film.srt"), FilmSubtitles);
        var other = folder.Combine("Neki drugi naziv.srt");
        File.WriteAllText(other, OtherSubtitles);
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Settings.Set(ShowSubtitlesSetting.Instance, false);
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Presenter.SubtitlePath == folder.Combine("Film.srt"));
            Pump(TimeSpan.FromMilliseconds(100));
            Assert.Null(scope.Form.Subtitle);

            var loading = scope.Presenter.LoadSubtitlesAsync(other);
            WaitUntil(() => loading.IsCompleted);

            Assert.True(scope.Settings.GetValue(ShowSubtitlesSetting.Instance));
            WaitUntil(() => scope.Form.Subtitle == "Drugi fajl");
        });
    }

    [Fact]
    public void UnreadableFile_ShowsMessage_AndKeepsNoSubtitles()
    {
        using var folder = new TempDirectory();
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Visible && scope.Presenter.Decoder is not null);

            var loading = scope.Presenter.LoadSubtitlesAsync(folder.Combine("Nema.srt"));
            WaitUntil(() => loading.IsCompleted);

            Assert.False(loading.Result);
            Assert.Null(scope.Presenter.SubtitlePath);
            Assert.Equal(VideoText.SubtitlesFailed, scope.Form.OsdMessage);
        });
    }

    [Fact]
    public void WithoutSubtitles_DelayKeysOnlyTellSo()
    {
        RunOnSta(scope =>
        {
            Assert.Equal(VideoText.NoSubtitles, scope.Presenter.StepSubtitleDelay(1));
            Assert.Equal(0, scope.Presenter.SubtitleDelayMilliseconds);
        });
    }

    [Fact]
    public void SubtitleStyle_FollowsSettings()
    {
        RunOnSta(scope =>
        {
            scope.Settings.Set(SubtitleSizeSetting.Instance, 150);
            scope.Settings.Set(SubtitleColorSetting.Instance, SubtitleColor.Yellow);
            WaitUntil(() => scope.Form.SubtitleStyle.SizePercent == 150);

            Assert.Equal(SubtitleSettings.ToColor(SubtitleColor.Yellow), scope.Form.SubtitleStyle.Color);
        });
    }

    [Fact]
    public void LyricsNextToSong_ShowUnderTheTitle_WhileTheWindowIsOpen()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Pesma.lrc"), "[00:01.00]Prvi stih\n[00:04.00]Drugi stih\n");
        var song = FileTrack(folder.Combine("Pesma.mp3"));

        RunOnSta(scope =>
        {
            scope.Presenter.ToggleWindow();
            scope.Player.SetSnapshot(Snapshot(song, PlayerStatus.Playing, TimeSpan.FromMilliseconds(2105)));
            WaitUntil(() => scope.Form.Subtitle == "Prvi stih");
            Assert.Null(scope.Presenter.Decoder);
            Assert.True(scope.Presenter.IsSongWithoutPicture);

            scope.Player.SetSnapshot(Snapshot(song, PlayerStatus.Playing, TimeSpan.FromMilliseconds(4105)));
            WaitUntil(() => scope.Form.Subtitle == "Drugi stih");
        });
    }

    [Fact]
    public void DownloadedSubtitles_AreSavedNextToTheVideo_AndShown()
    {
        using var folder = new TempDirectory();
        var path = folder.Combine("Film.mp4");
        var film = FileTrack(path);
        var provider = new SubtitleSearchServiceTests.FakeProvider("Test", []);
        var result = new SubtitleSearchResult(provider, "1", "Film.srt", SubtitleLanguage.Serbian, "Serbian", "srt");

        RunOnSta(scope =>
        {
            // I kad je prikaz titlova bio isključen, skinut titl se odmah vidi.
            scope.Settings.Set(ShowSubtitlesSetting.Instance, false);
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Presenter.Decoder is not null);

            var saving = scope.Presenter.SaveDownloadedSubtitlesAsync(path, result, System.Text.Encoding.UTF8.GetBytes(OtherSubtitles));
            WaitUntil(() => saving.IsCompleted);

            Assert.Equal(folder.Combine("Film.sr.srt"), saving.Result);
            WaitUntil(() => scope.Form.Subtitle == "Drugi fajl");
            Assert.True(scope.Settings.GetValue(ShowSubtitlesSetting.Instance));
            Assert.Equal(folder.Combine("Film.sr.srt"), scope.Presenter.SubtitlePath);
        });
    }

    [Fact]
    public void SearchRequest_VideoFromFileName_SongFromTags()
    {
        RunOnSta(scope =>
        {
            var video = scope.Presenter.CreateSearchRequest(@"C:\Filmovi\Breaking.Bad.S02E03.720p.mkv", track: null, isSong: false);
            Assert.Equal("Breaking Bad", video.Query);
            Assert.Equal(2, video.Season);
            Assert.Equal(3, video.Episode);
            Assert.Equal(@"C:\Filmovi\Breaking.Bad.S02E03.720p.mkv", video.FilePath);
            Assert.Equal([SubtitleLanguage.Serbian, SubtitleLanguage.English], video.Languages);

            var track = new Track(LocalFileLocation.FromPath(@"C:\Muzika\01.mp3")) { Artist = "Izvođač", Title = "Pesma", Duration = TimeSpan.FromSeconds(200) };
            var song = scope.Presenter.CreateSearchRequest(@"C:\Muzika\01.mp3", track, isSong: true);
            Assert.Equal("Izvođač - Pesma", song.Query);
            Assert.Equal("Izvođač", song.Artist);
            Assert.Equal("Pesma", song.Title);
            Assert.Equal(TimeSpan.FromSeconds(200), song.Duration);
            Assert.Null(song.FilePath);
        });
    }

    [Fact]
    public void Menu_HasCheckOnline_WithEachServiceAndAll()
    {
        using var online = new SubtitleSearchService(
        [
            new SubtitleSearchServiceTests.FakeProvider("OpenSubtitles.org", []),
            new SubtitleSearchServiceTests.FakeProvider("lrclib.net", [], isForLyrics: true),
        ]);

        RunOnSta(
            scope =>
            {
                scope.Presenter.Menu.UpdateItems();
                var subtitles = scope.Presenter.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(item => item.Text == "Subtitles");
                var check = subtitles.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(item => item.Text == "Check for subtitles online");
                Assert.Equal(
                    ["OpenSubtitles.org", "lrclib.net (lyrics)", "All"],
                    check.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Select(item => item.Text));
                Assert.Contains(subtitles.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>(), item => item.Text == "Find subtitles manually…");

                // Bez pesme koja svira nema šta da se traži.
                Assert.False(check.Enabled);
            },
            online: online);
    }

    [Fact]
    public void Menu_WithoutOnlineService_HasNoCheckOnline()
    {
        RunOnSta(scope =>
        {
            var subtitles = scope.Presenter.Menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(item => item.Text == "Subtitles");
            Assert.DoesNotContain(subtitles.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>(), item => item.Text == "Check for subtitles online");
        });
    }

    [Fact]
    public void ChangingTheEncoding_ReadsTheSubtitlesAgain()
    {
        using var folder = new TempDirectory();

        // "ovo šđ" u Windows-1250 (bez oznake): Auto ga čita kao latinicu, Windows-1252 drugačije.
        File.WriteAllBytes(folder.Combine("Film.srt"), [.. "1\n00:00:00,000 --> 00:00:10,000\novo "u8, 0x9A, 0xF0, (byte)'\n']);
        var film = FileTrack(folder.Combine("Film.mp4"));

        RunOnSta(scope =>
        {
            scope.Player.SetSnapshot(Snapshot(film, PlayerStatus.Playing, TimeSpan.FromMilliseconds(1105)));
            WaitUntil(() => scope.Form.Subtitle == "ovo šđ");

            scope.Settings.Set(SubtitleEncodingSetting.Instance, SubtitleEncoding.Western);
            WaitUntil(() => scope.Form.Subtitle == "ovo šð");
        });
    }

    private static Track FileTrack(string path) => new(LocalFileLocation.FromPath(path)) { Title = Path.GetFileNameWithoutExtension(path) };
}
