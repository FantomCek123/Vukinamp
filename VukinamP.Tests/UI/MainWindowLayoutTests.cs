using System.Drawing;
using VukinamP.UI.MainWindow;

namespace VukinamP.Tests.UI;

public sealed class MainWindowLayoutTests
{
    private static readonly MainWindowPart[] Controls =
    [
        MainWindowPart.MenuButton,
        MainWindowPart.MinimizeButton,
        MainWindowPart.CloseButton,
        MainWindowPart.Time,
        MainWindowPart.Transition,
        MainWindowPart.Volume,
        MainWindowPart.Balance,
        MainWindowPart.PositionBar,
        MainWindowPart.Previous,
        MainWindowPart.Play,
        MainWindowPart.Pause,
        MainWindowPart.Stop,
        MainWindowPart.Next,
        MainWindowPart.Eject,
        MainWindowPart.Shuffle,
        MainWindowPart.Repeat,
        MainWindowPart.Playlist,
    ];

    [Fact]
    public void Mute_IsWhereWinampHasEq_LeftOfPlaylistToggle()
    {
        Assert.Equal(new Rectangle(219, 58, 23, 12), MainWindowLayout.Mute);
        Assert.True(MainWindowLayout.Mute.Right <= MainWindowLayout.PlaylistToggle.Left);
        Assert.True(MainWindowLayout.Mute.Left > MainWindowLayout.Balance.Right);
    }

    [Fact]
    public void Mute_IsOnlyAnIndicator_NotClickable()
    {
        var center = new Point(MainWindowLayout.Mute.X + (MainWindowLayout.Mute.Width / 2), MainWindowLayout.Mute.Y + (MainWindowLayout.Mute.Height / 2));

        Assert.Equal(MainWindowPart.None, MainWindowLayout.HitTest(center));
    }

    [Fact]
    public void Size_IsClassicMainWindow() => Assert.Equal(new Size(275, 116), MainWindowLayout.Size);

    [Fact]
    public void AllParts_AreInsideWindow()
    {
        var window = new Rectangle(Point.Empty, MainWindowLayout.Size);

        foreach (var part in Controls.Append(MainWindowPart.TitleBar))
        {
            Assert.True(window.Contains(MainWindowLayout.GetBounds(part)), part.ToString());
        }

        Assert.True(window.Contains(MainWindowLayout.Display));
        Assert.True(window.Contains(MainWindowLayout.TitleDisplay));
    }

    [Fact]
    public void MinimizeButton_IsRightNextToClose() =>
        Assert.InRange(MainWindowLayout.CloseButton.Left - MainWindowLayout.MinimizeButton.Right, 0, 1);

    [Fact]
    public void Controls_DoNotOverlap()
    {
        for (var i = 0; i < Controls.Length; i++)
        {
            for (var j = i + 1; j < Controls.Length; j++)
            {
                var first = MainWindowLayout.GetBounds(Controls[i]);
                var second = MainWindowLayout.GetBounds(Controls[j]);
                Assert.False(first.IntersectsWith(second), $"{Controls[i]} i {Controls[j]} se preklapaju.");
            }
        }
    }

    [Fact]
    public void HitTest_CenterOfEachControl_IsThatControl()
    {
        foreach (var part in Controls)
        {
            var bounds = MainWindowLayout.GetBounds(part);
            var center = new Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));

            Assert.Equal(part, MainWindowLayout.HitTest(center));
        }
    }

    [Fact]
    public void HitTest_TitleBarOutsideButtons_IsTitleBar()
    {
        Assert.Equal(MainWindowPart.TitleBar, MainWindowLayout.HitTest(new Point(130, 5)));
        Assert.Equal(MainWindowPart.TitleBar, MainWindowLayout.HitTest(new Point(1, 1)));
    }

    [Theory]
    [InlineData(5, 50)]
    [InlineData(105, 45)]
    [InlineData(270, 110)]
    public void HitTest_Background_IsNone(int x, int y) =>
        Assert.Equal(MainWindowPart.None, MainWindowLayout.HitTest(new Point(x, y)));

    [Fact]
    public void TransitionDisplay_IsBelowTitle_AndAboveSliders()
    {
        var transition = MainWindowLayout.Transition;

        Assert.False(transition.IntersectsWith(MainWindowLayout.TitleDisplay));
        Assert.False(transition.IntersectsWith(MainWindowLayout.Display));
        Assert.True(transition.Top >= MainWindowLayout.TitleDisplay.Bottom);
        Assert.True(transition.Bottom <= MainWindowLayout.Volume.Top);
        Assert.Equal(MainWindowPart.Transition, MainWindowLayout.HitTest(new Point(transition.Left + 1, transition.Top + 1)));
    }

    [Fact]
    public void TimeGlyphs_AreInsideTimeArea()
    {
        Assert.True(MainWindowLayout.Time.Contains(MainWindowLayout.TimeMinus));
        Assert.True(MainWindowLayout.Time.Contains(MainWindowLayout.TimeColon));
        Assert.Equal(4, MainWindowLayout.TimeDigits.Count);
        Assert.All(MainWindowLayout.TimeDigits, digit => Assert.True(MainWindowLayout.Time.Contains(digit)));
        Assert.True(MainWindowLayout.TitleDisplay.Contains(MainWindowLayout.TitleText));
        Assert.True(MainWindowLayout.Display.Contains(MainWindowLayout.Time));
        Assert.True(MainWindowLayout.Display.Contains(MainWindowLayout.StatusIndicator));
    }

    [Fact]
    public void Thumbs_FitTheirTracks()
    {
        Assert.True(MainWindowLayout.VolumeThumb.Width < MainWindowLayout.Volume.Width);
        Assert.True(MainWindowLayout.VolumeThumb.Height <= MainWindowLayout.Volume.Height);
        Assert.True(MainWindowLayout.BalanceThumb.Width < MainWindowLayout.Balance.Width);
        Assert.True(MainWindowLayout.PositionThumb.Width < MainWindowLayout.PositionBar.Width);
        Assert.True(MainWindowLayout.PositionThumb.Height <= MainWindowLayout.PositionBar.Height);
    }
}
