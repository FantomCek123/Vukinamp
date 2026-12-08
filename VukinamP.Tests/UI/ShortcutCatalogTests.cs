using System.Windows.Forms;
using VukinamP.UI.Shortcuts;

namespace VukinamP.Tests.UI;

public sealed class ShortcutCatalogTests
{
    [Fact]
    public void EveryEntry_HasTextNameAndDescription()
    {
        foreach (var shortcut in ShortcutCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(shortcut.KeyText));
            Assert.False(string.IsNullOrWhiteSpace(shortcut.Name));
            Assert.False(string.IsNullOrWhiteSpace(shortcut.Description));
        }
    }

    [Fact]
    public void KeysWithActions_AreUniqueWithinEachWindow()
    {
        foreach (var scope in new[] { ShortcutScope.MainWindow, ShortcutScope.PlaylistEditor, ShortcutScope.VideoWindow })
        {
            var keys = ShortcutCatalog.All
                .Where(shortcut => shortcut.Action != ShortcutAction.None)
                .Where(shortcut => shortcut.Scope == ShortcutScope.Everywhere || shortcut.Scope == scope)
                .Select(shortcut => shortcut.Keys)
                .ToList();

            Assert.Equal(keys.Count, keys.Distinct().Count());
        }
    }

    [Fact]
    public void EveryAction_HasAShortcut()
    {
        foreach (var action in Enum.GetValues<ShortcutAction>().Where(action => action != ShortcutAction.None))
        {
            Assert.NotEqual(string.Empty, ShortcutCatalog.GetKeyText(action));
        }
    }

    [Theory]
    [InlineData(Keys.X, ShortcutScope.MainWindow, ShortcutAction.Play)]
    [InlineData(Keys.X, ShortcutScope.PlaylistEditor, ShortcutAction.Play)]
    [InlineData(Keys.Up, ShortcutScope.MainWindow, ShortcutAction.VolumeUp)]
    [InlineData(Keys.Up, ShortcutScope.PlaylistEditor, ShortcutAction.None)]
    [InlineData(Keys.Q, ShortcutScope.PlaylistEditor, ShortcutAction.Enqueue)]
    [InlineData(Keys.Q, ShortcutScope.MainWindow, ShortcutAction.None)]
    [InlineData(Keys.Alt | Keys.E, ShortcutScope.PlaylistEditor, ShortcutAction.TogglePlaylistEditor)]
    [InlineData(Keys.Control | Keys.D, ShortcutScope.PlaylistEditor, ShortcutAction.ToggleDoubleSize)]
    [InlineData(Keys.Control | Keys.T, ShortcutScope.MainWindow, ShortcutAction.ShowTransition)]
    [InlineData(Keys.Control | Keys.T, ShortcutScope.PlaylistEditor, ShortcutAction.ShowTransition)]
    [InlineData(Keys.M, ShortcutScope.MainWindow, ShortcutAction.ToggleMute)]
    [InlineData(Keys.M, ShortcutScope.PlaylistEditor, ShortcutAction.ToggleMute)]
    [InlineData(Keys.Control | Keys.A, ShortcutScope.MainWindow, ShortcutAction.ToggleAlwaysOnTop)]
    [InlineData(Keys.Control | Keys.A, ShortcutScope.PlaylistEditor, ShortcutAction.None)]
    [InlineData(Keys.L, ShortcutScope.MainWindow, ShortcutAction.ShowSearch)]
    [InlineData(Keys.L, ShortcutScope.PlaylistEditor, ShortcutAction.ShowSearch)]
    [InlineData(Keys.Control | Keys.F, ShortcutScope.MainWindow, ShortcutAction.None)]
    [InlineData(Keys.P, ShortcutScope.MainWindow, ShortcutAction.Pause)]
    [InlineData(Keys.P, ShortcutScope.VideoWindow, ShortcutAction.Pause)]
    [InlineData(Keys.Space, ShortcutScope.MainWindow, ShortcutAction.Pause)]
    [InlineData(Keys.Space, ShortcutScope.PlaylistEditor, ShortcutAction.Pause)]
    [InlineData(Keys.Space, ShortcutScope.VideoWindow, ShortcutAction.Pause)]
    [InlineData(Keys.C, ShortcutScope.MainWindow, ShortcutAction.None)]
    [InlineData(Keys.J, ShortcutScope.PlaylistEditor, ShortcutAction.None)]
    [InlineData(Keys.None, ShortcutScope.MainWindow, ShortcutAction.None)]
    [InlineData(Keys.Delete, ShortcutScope.PlaylistEditor, ShortcutAction.None)]
    [InlineData(Keys.Alt | Keys.V, ShortcutScope.MainWindow, ShortcutAction.ToggleVideoWindow)]
    [InlineData(Keys.Alt | Keys.V, ShortcutScope.PlaylistEditor, ShortcutAction.ToggleVideoWindow)]
    [InlineData(Keys.Alt | Keys.V, ShortcutScope.VideoWindow, ShortcutAction.ToggleVideoWindow)]
    [InlineData(Keys.Control | Keys.Oemplus, ShortcutScope.MainWindow, ShortcutAction.AudioDelayIncrease)]
    [InlineData(Keys.Control | Keys.Add, ShortcutScope.VideoWindow, ShortcutAction.AudioDelayIncrease)]
    [InlineData(Keys.Control | Keys.OemMinus, ShortcutScope.PlaylistEditor, ShortcutAction.AudioDelayDecrease)]
    [InlineData(Keys.Control | Keys.Subtract, ShortcutScope.VideoWindow, ShortcutAction.AudioDelayDecrease)]
    [InlineData(Keys.Control | Keys.D0, ShortcutScope.VideoWindow, ShortcutAction.AudioDelayReset)]
    [InlineData(Keys.Control | Keys.NumPad0, ShortcutScope.MainWindow, ShortcutAction.AudioDelayReset)]
    [InlineData(Keys.Add, ShortcutScope.MainWindow, ShortcutAction.None)]
    [InlineData(Keys.X, ShortcutScope.VideoWindow, ShortcutAction.Play)]
    [InlineData(Keys.Up, ShortcutScope.VideoWindow, ShortcutAction.VolumeUp)]
    [InlineData(Keys.Down, ShortcutScope.VideoWindow, ShortcutAction.VolumeDown)]
    [InlineData(Keys.Down, ShortcutScope.PlaylistEditor, ShortcutAction.None)]
    [InlineData(Keys.Left, ShortcutScope.VideoWindow, ShortcutAction.SeekBackward)]
    [InlineData(Keys.Right, ShortcutScope.VideoWindow, ShortcutAction.SeekForward)]
    [InlineData(Keys.N, ShortcutScope.VideoWindow, ShortcutAction.Next)]
    [InlineData(Keys.M, ShortcutScope.VideoWindow, ShortcutAction.ToggleMute)]
    [InlineData(Keys.Control | Keys.S, ShortcutScope.MainWindow, ShortcutAction.SaveFile)]
    [InlineData(Keys.Control | Keys.S, ShortcutScope.PlaylistEditor, ShortcutAction.SaveFile)]
    [InlineData(Keys.Control | Keys.S, ShortcutScope.VideoWindow, ShortcutAction.SaveFile)]
    [InlineData(Keys.Shift | Keys.S, ShortcutScope.VideoWindow, ShortcutAction.TakeSnapshot)]
    public void Find_UsesScope(Keys keys, ShortcutScope scope, ShortcutAction expected) =>
        Assert.Equal(expected, ShortcutCatalog.Find(keys, scope));

    [Fact]
    public void GetKeyText_IsShownText() => Assert.Equal("Ctrl+D", ShortcutCatalog.GetKeyText(ShortcutAction.ToggleDoubleSize));
}
