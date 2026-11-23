using VukinamP.Infrastructure.Paths;

namespace VukinamP.Tests.Infrastructure;

public sealed class AppPathsTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    private string AppDirectory => _directory.Combine("app");

    private string LocalAppData => _directory.Combine("local");

    private void CreatePortableMarker()
    {
        Directory.CreateDirectory(AppDirectory);
        File.WriteAllText(Path.Combine(AppDirectory, AppPaths.PortableMarkerFileName), string.Empty);
    }

    [Fact]
    public void Resolve_WithoutMarker_UsesLocalAppData()
    {
        Directory.CreateDirectory(AppDirectory);

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(LocalAppData, "VukinamP"), paths.RootDirectory);
    }

    [Fact]
    public void Resolve_WithMarker_UsesApplicationDirectory()
    {
        CreatePortableMarker();

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.True(paths.IsPortable);
        Assert.Equal(AppDirectory, paths.RootDirectory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resolve_AllPathsAreUnderRootAndFullyQualified(bool portable)
    {
        Directory.CreateDirectory(AppDirectory);
        if (portable)
        {
            CreatePortableMarker();
        }

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.Equal(Path.Combine(paths.RootDirectory, "settings.json"), paths.SettingsFile);
        Assert.Equal(Path.Combine(paths.RootDirectory, "session.json"), paths.SessionFile);
        Assert.Equal(Path.Combine(paths.RootDirectory, "loudness.json"), paths.LoudnessCacheFile);
        Assert.Equal(Path.Combine(paths.RootDirectory, "search-index.bin"), paths.SearchIndexFile);
        Assert.Equal(Path.Combine(paths.RootDirectory, "playlists"), paths.PlaylistsDirectory);
        Assert.Equal(Path.Combine(paths.RootDirectory, "cache"), paths.CacheDirectory);
        Assert.Equal(Path.Combine(paths.RootDirectory, "tools"), paths.ToolsDirectory);
        Assert.Equal(Path.Combine(paths.RootDirectory, "logs"), paths.LogsDirectory);
        foreach (var path in new[]
                 {
                     paths.RootDirectory, paths.SettingsFile, paths.SessionFile, paths.LoudnessCacheFile, paths.SearchIndexFile,
                     paths.PlaylistsDirectory, paths.CacheDirectory, paths.ToolsDirectory, paths.LogsDirectory,
                 })
        {
            Assert.True(Path.IsPathFullyQualified(path), path);
        }
    }

    [Fact]
    public void Resolve_DoesNotCreateAnyFolders()
    {
        Directory.CreateDirectory(AppDirectory);

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.False(Directory.Exists(paths.RootDirectory));
    }

    [Fact]
    public void Resolve_MarkerNextToProgram_OnlyCountsInThatFolder()
    {
        // Marker u drugom folderu ne uključuje prenosivi režim.
        Directory.CreateDirectory(AppDirectory);
        var elsewhere = _directory.Combine("elsewhere");
        Directory.CreateDirectory(elsewhere);
        File.WriteAllText(Path.Combine(elsewhere, AppPaths.PortableMarkerFileName), string.Empty);

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.False(paths.IsPortable);
    }

    [Fact]
    public void Resolve_BlankArguments_Throw()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.Resolve(" ", LocalAppData));
        Assert.Throws<ArgumentException>(() => AppPaths.Resolve(AppDirectory, ""));
    }

    [Fact]
    public void Resolve_LegacyPortableMarker_UsesApplicationDirectory()
    {
        Directory.CreateDirectory(AppDirectory);
        File.WriteAllText(Path.Combine(AppDirectory, AppPaths.LegacyPortableMarkerFileName), string.Empty);

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.True(paths.IsPortable);
        Assert.Equal(AppDirectory, paths.RootDirectory);
    }

    [Fact]
    public void Resolve_OnlyLegacyDataFolder_UsesIt()
    {
        // Preimenovanje nije uspelo (npr. stara verzija još radi): podešavanja se čitaju iz starog foldera.
        Directory.CreateDirectory(AppDirectory);
        Directory.CreateDirectory(Path.Combine(LocalAppData, "VuknamP"));

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.Equal(Path.Combine(LocalAppData, "VuknamP"), paths.RootDirectory);
    }

    [Fact]
    public void Resolve_BothDataFolders_UsesNewOne()
    {
        Directory.CreateDirectory(Path.Combine(LocalAppData, "VuknamP"));
        Directory.CreateDirectory(Path.Combine(LocalAppData, "VukinamP"));

        var paths = AppPaths.Resolve(AppDirectory, LocalAppData);

        Assert.Equal(Path.Combine(LocalAppData, "VukinamP"), paths.RootDirectory);
    }

    [Fact]
    public void MoveLegacyDataFolder_RenamesOldFolderWithItsFiles()
    {
        var legacy = Path.Combine(LocalAppData, "VuknamP");
        Directory.CreateDirectory(Path.Combine(legacy, "playlists"));
        File.WriteAllText(Path.Combine(legacy, "settings.json"), "{}");

        Assert.True(AppPaths.MoveLegacyDataFolder(LocalAppData));

        Assert.False(Directory.Exists(legacy));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(LocalAppData, "VukinamP", "settings.json")));
        Assert.True(Directory.Exists(Path.Combine(LocalAppData, "VukinamP", "playlists")));
    }

    [Fact]
    public void MoveLegacyDataFolder_NewFolderExists_LeavesBoth()
    {
        Directory.CreateDirectory(Path.Combine(LocalAppData, "VuknamP"));
        Directory.CreateDirectory(Path.Combine(LocalAppData, "VukinamP"));

        Assert.False(AppPaths.MoveLegacyDataFolder(LocalAppData));

        Assert.True(Directory.Exists(Path.Combine(LocalAppData, "VuknamP")));
    }

    [Fact]
    public void MoveLegacyDataFolder_NoOldFolder_DoesNothing()
    {
        Assert.False(AppPaths.MoveLegacyDataFolder(LocalAppData));
        Assert.False(Directory.Exists(Path.Combine(LocalAppData, "VukinamP")));
    }

    [Fact]
    public void MoveLegacyDataFolder_FileInUse_KeepsOldFolder()
    {
        var legacy = Path.Combine(LocalAppData, "VuknamP");
        Directory.CreateDirectory(legacy);
        using (File.Open(Path.Combine(legacy, "settings.json"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(AppPaths.MoveLegacyDataFolder(LocalAppData));
        }

        Assert.True(Directory.Exists(legacy));
        Assert.Equal(legacy, AppPaths.Resolve(AppDirectory, LocalAppData).RootDirectory);
    }

    [Fact]
    public void ForCurrentProcess_ReturnsFullPaths()
    {
        var paths = AppPaths.ForCurrentProcess();

        Assert.True(Path.IsPathFullyQualified(paths.RootDirectory));
        Assert.Equal(Path.Combine(paths.RootDirectory, "settings.json"), paths.SettingsFile);
    }
}
