using VuknamP.Core.Media;
using VuknamP.Core.Settings;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Tests.Infrastructure;
using VuknamP.UI.Settings;
using VuknamP.UI.VideoWindow;

namespace VuknamP.Tests.UI.VideoWindow;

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

    private static Track FileTrack(string path) => new(LocalFileLocation.FromPath(path)) { Title = Path.GetFileNameWithoutExtension(path) };
}
