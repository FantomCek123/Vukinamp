using Microsoft.Extensions.Logging.Abstractions;
using VuknamP.UI.Shell;

namespace VuknamP.Tests.UI.Shell;

public sealed class AppShortcutsTests : IDisposable
{
    private const string Exe = @"D:\Programi\VuknamP\VuknamP.exe";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "VuknamP.Tests", "Shortcuts", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void OnStartup_CreatesBothShortcuts()
    {
        var store = new FakeStore();
        var shortcuts = Create(store);

        shortcuts.OnStartup(startMenu: true, desktop: true);

        Assert.Equal(Exe, store.Links[shortcuts.StartMenuLink]);
        Assert.Equal(Exe, store.Links[shortcuts.DesktopLink]);
        Assert.EndsWith(@"\Start\VuknamP.lnk", shortcuts.StartMenuLink, StringComparison.Ordinal);
    }

    [Fact]
    public void OnStartup_CorrectShortcut_IsNotRewritten()
    {
        var store = new FakeStore();
        var shortcuts = Create(store);
        store.Links[shortcuts.StartMenuLink] = Exe.ToUpperInvariant();

        shortcuts.OnStartup(startMenu: true, desktop: false);

        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void OnStartup_MovedProgram_FixesShortcut()
    {
        var store = new FakeStore();
        var shortcuts = Create(store);
        store.Links[shortcuts.DesktopLink] = @"C:\Stari folder\VuknamP.exe";

        shortcuts.OnStartup(startMenu: false, desktop: true);

        Assert.Equal(Exe, store.Links[shortcuts.DesktopLink]);
    }

    [Fact]
    public void OnStartup_Disabled_DeletesNothing()
    {
        var store = new FakeStore();
        var shortcuts = Create(store);
        store.Links[shortcuts.DesktopLink] = Exe;

        shortcuts.OnStartup(startMenu: false, desktop: false);

        Assert.True(store.Links.ContainsKey(shortcuts.DesktopLink));
    }

    [Fact]
    public void TurningOff_DeletesOnlyVuknamPShortcut()
    {
        var store = new FakeStore();
        var shortcuts = Create(store);
        store.Links[shortcuts.StartMenuLink] = @"C:\Druga kopija\VuknamP.exe";
        store.Links[shortcuts.DesktopLink] = @"C:\Nesto drugo\Player.exe";

        Assert.True(shortcuts.ApplyStartMenu(isEnabled: false));
        Assert.True(shortcuts.ApplyDesktop(isEnabled: false));

        Assert.False(store.Links.ContainsKey(shortcuts.StartMenuLink));
        Assert.True(store.Links.ContainsKey(shortcuts.DesktopLink));
    }

    [Fact]
    public void Failure_IsLogged_NotThrown()
    {
        var shortcuts = Create(new FakeStore { Fail = true });

        Assert.False(shortcuts.ApplyDesktop(isEnabled: true));
    }

    [Fact]
    public void ShellLinkStore_WritesAndReadsRealShortcut()
    {
        var target = Path.Combine(_root, "Program", "VuknamP.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, [0]);
        var link = Path.Combine(_root, "Start", "VuknamP.lnk");

        ShellLinkStore.Instance.Write(link, target, AppShortcuts.Description);

        Assert.True(File.Exists(link));
        Assert.Equal(target, ShellLinkStore.Instance.ReadTarget(link), ignoreCase: true);

        ShellLinkStore.Instance.Delete(link);

        Assert.False(File.Exists(link));
        Assert.Null(ShellLinkStore.Instance.ReadTarget(link));
    }

    private AppShortcuts Create(IShellLinkStore store) =>
        new(store, Exe, Path.Combine(_root, "Start"), Path.Combine(_root, "Desktop"), NullLogger.Instance);

    private sealed class FakeStore : IShellLinkStore
    {
        public Dictionary<string, string> Links { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int Writes { get; private set; }

        public bool Fail { get; init; }

        public string? ReadTarget(string linkPath) =>
            Fail ? throw new UnauthorizedAccessException() : Links.GetValueOrDefault(linkPath);

        public void Write(string linkPath, string targetPath, string description)
        {
            Writes++;
            Links[linkPath] = targetPath;
        }

        public void Delete(string linkPath) => Links.Remove(linkPath);
    }
}
