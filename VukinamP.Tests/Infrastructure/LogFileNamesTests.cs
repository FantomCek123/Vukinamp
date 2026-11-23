using VukinamP.Infrastructure.Logging;

namespace VukinamP.Tests.Infrastructure;

/// <summary>Imena fajlova loga po danu i rednom broju, i izbor najstarijih fajlova za brisanje.</summary>
public sealed class LogFileNamesTests
{
    private static readonly DateOnly Day = new(2026, 11, 12);

    [Fact]
    public void Build_FirstFileOfDay_HasNoIndex() =>
        Assert.Equal("VukinamP-20261112.log", LogFileNames.Build(Day, 1));

    [Fact]
    public void Build_LaterFile_HasIndex() =>
        Assert.Equal("VukinamP-20261112-3.log", LogFileNames.Build(Day, 3));

    [Fact]
    public void Build_IndexBelowOne_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LogFileNames.Build(Day, 0));

    [Fact]
    public void SelectForDeletion_KeepsNewestAndCurrent()
    {
        var root = Path.GetTempPath();
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var files = Enumerable.Range(1, 5)
            .Select(day => new LogFileInfo(Path.Combine(root, $"VukinamP-202611{day:D2}.log"), start.AddDays(day)))
            .ToList();

        // Trenutni je najstariji po vremenu (npr. sat je vraćen), ali se ne briše i računa se među zadržane.
        var current = files[0].Path;
        var deleted = LogFileNames.SelectForDeletion(files, keep: 3, current);

        Assert.Equal([files[2].Path, files[1].Path], deleted);
    }

    [Fact]
    public void SelectForDeletion_WithoutCurrent_KeepsNewest()
    {
        var root = Path.GetTempPath();
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var files = Enumerable.Range(1, 3)
            .Select(day => new LogFileInfo(Path.Combine(root, $"VukinamP-202611{day:D2}.log"), start.AddDays(day)))
            .ToList();

        Assert.Equal([files[0].Path], LogFileNames.SelectForDeletion(files, keep: 2, currentPath: null));
        Assert.Empty(LogFileNames.SelectForDeletion(files, keep: 3, currentPath: null));
    }
}
