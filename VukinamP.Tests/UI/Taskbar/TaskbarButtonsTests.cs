using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Transitions;
using VukinamP.UI.Taskbar;

namespace VukinamP.Tests.UI.Taskbar;

public sealed class TaskbarButtonsTests
{
    private const int ClickedHighWord = TaskbarButtons.ClickedNotification << 16;

    [Theory]
    [InlineData(TaskbarButton.Previous)]
    [InlineData(TaskbarButton.PlayPause)]
    [InlineData(TaskbarButton.Next)]
    public void TryGetClicked_ThumbButtonClick_ReturnsButton(TaskbarButton button)
    {
        Assert.True(TaskbarButtons.TryGetClicked(ClickedHighWord | (int)button, out var clicked));
        Assert.Equal(button, clicked);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0x10000 | 2)]
    [InlineData(ClickedHighWord | 99)]
    [InlineData(ClickedHighWord)]
    public void TryGetClicked_OtherCommands_AreIgnored(int wParam) =>
        Assert.False(TaskbarButtons.TryGetClicked(wParam, out _));

    [Theory]
    [InlineData(PlayerStatus.Playing, true)]
    [InlineData(PlayerStatus.Loading, true)]
    [InlineData(PlayerStatus.Paused, false)]
    [InlineData(PlayerStatus.Stopped, false)]
    public void ShowsPause_OnlyWhilePlaying(PlayerStatus status, bool expected) =>
        Assert.Equal(expected, TaskbarButtons.ShowsPause(status));

    [Fact]
    public void GlyphAndToolTip_MiddleButtonFollowsState()
    {
        Assert.Equal(TaskbarGlyph.Pause, TaskbarButtons.GetGlyph(TaskbarButton.PlayPause, showsPause: true));
        Assert.Equal(TaskbarGlyph.Play, TaskbarButtons.GetGlyph(TaskbarButton.PlayPause, showsPause: false));
        Assert.Equal("Pause", TaskbarButtons.GetToolTip(TaskbarButton.PlayPause, showsPause: true));
        Assert.Equal("Play", TaskbarButtons.GetToolTip(TaskbarButton.PlayPause, showsPause: false));
        Assert.Equal(TaskbarGlyph.Previous, TaskbarButtons.GetGlyph(TaskbarButton.Previous, showsPause: true));
        Assert.Equal("Next", TaskbarButtons.GetToolTip(TaskbarButton.Next, showsPause: false));
        Assert.Equal([TaskbarButton.Previous, TaskbarButton.PlayPause, TaskbarButton.Next], TaskbarButtons.All);
    }

    [Fact]
    public void Execute_SendsPlayerCommands()
    {
        var player = new RecordingPlayer(PlaylistSet.Empty, new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), false, false, [1.0]));

        TaskbarButtons.Execute(player, TaskbarButton.Previous);
        TaskbarButtons.Execute(player, TaskbarButton.PlayPause);
        TaskbarButtons.Execute(player, TaskbarButton.Next);

        Assert.Equal(["Previous", "PlayPause", "Next"], player.Commands);
    }

    [Theory]
    [InlineData(TaskbarGlyph.Previous)]
    [InlineData(TaskbarGlyph.Play)]
    [InlineData(TaskbarGlyph.Pause)]
    [InlineData(TaskbarGlyph.Next)]
    public void Draw_GlyphHasColorAndTransparentCorners(TaskbarGlyph glyph)
    {
        using var bitmap = TaskbarIcons.Draw(glyph, 32, TaskbarIcons.DarkThemeGlyph);

        Assert.Equal(new Size(32, 32), bitmap.Size);
        Assert.Equal(0, bitmap.GetPixel(0, 0).A);
        Assert.Equal(0, bitmap.GetPixel(31, 31).A);
        Assert.Contains(
            Enumerable.Range(0, 32 * 32).Select(i => bitmap.GetPixel(i % 32, i / 32)),
            pixel => pixel.ToArgb() == TaskbarIcons.DarkThemeGlyph.ToArgb());
    }

    [Fact]
    public void Draw_PlayAndPause_Differ()
    {
        using var play = TaskbarIcons.Draw(TaskbarGlyph.Play, 16, Color.White);
        using var pause = TaskbarIcons.Draw(TaskbarGlyph.Pause, 16, Color.White);

        var differs = false;
        for (var x = 0; x < 16 && !differs; x++)
        {
            for (var y = 0; y < 16 && !differs; y++)
            {
                differs = play.GetPixel(x, y).A != pause.GetPixel(x, y).A;
            }
        }

        Assert.True(differs);
    }

    [Fact]
    public void ButtonCreatedMessage_IsRegistered() => Assert.InRange(TaskbarThumbButtons.ButtonCreatedMessage, 0xC000, 0xFFFF);

    [Fact]
    public void ThumbButtons_WithRealTaskbar_DoNotThrow()
    {
        RunOnSta(() =>
        {
            using var form = new Form { ShowInTaskbar = true };
            using var buttons = new TaskbarThumbButtons(form.Handle);

            // Skriven prozor nema dugme na traci; neuspeh Windowsa ide u log, a ne kao izuzetak.
            buttons.OnButtonCreated(showsPause: false);
            buttons.Update(showsPause: true);
            buttons.Dispose();
            buttons.OnButtonCreated(showsPause: true);

            Assert.False(buttons.IsAdded);
        });
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
