using VukinamP.UI.Saving;

namespace VukinamP.Tests.UI.Saving;

public sealed class FileSaveCopierTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "VukinamP.Tests", "Save", Guid.NewGuid().ToString("N"));
    private readonly string _source;

    public FileSaveCopierTests()
    {
        Directory.CreateDirectory(_root);
        _source = Path.Combine(_root, "Pesma.mp3");
        File.WriteAllBytes(_source, [1, 2, 3, 4, 5]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void CopyToFolder_CreatesMissingFolder_AndCopies()
    {
        var folder = Path.Combine(_root, "Novi", "Folder");

        var result = FileSaveCopier.CopyToFolder(_source, "Izvođač - Pesma.mp3", folder);

        Assert.Equal(SaveFileOutcome.Copied, result.Outcome);
        Assert.Equal(Path.Combine(folder, "Izvođač - Pesma.mp3"), result.TargetPath);
        Assert.Equal(File.ReadAllBytes(_source), File.ReadAllBytes(result.TargetPath));
        Assert.Empty(Directory.GetFiles(folder, "*.partial"));
    }

    [Fact]
    public void CopyToFolder_SameFileAlreadyThere_DoesNotCopyAgain()
    {
        var folder = Path.Combine(_root, "Kopije");
        FileSaveCopier.CopyToFolder(_source, "Pesma.mp3", folder);

        var result = FileSaveCopier.CopyToFolder(_source, "Pesma.mp3", folder);

        Assert.Equal(SaveFileOutcome.AlreadyThere, result.Outcome);
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public void CopyToFolder_DifferentFileWithSameName_GetsNumber()
    {
        var folder = Path.Combine(_root, "Kopije");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "Pesma.mp3"), [9]);

        var result = FileSaveCopier.CopyToFolder(_source, "Pesma.mp3", folder);

        Assert.Equal(SaveFileOutcome.Copied, result.Outcome);
        Assert.Equal(Path.Combine(folder, "Pesma (2).mp3"), result.TargetPath);
        Assert.Equal([9], File.ReadAllBytes(Path.Combine(folder, "Pesma.mp3")));
    }

    [Fact]
    public void CopyToFolder_SourceFolder_IsAlreadyThere()
    {
        var result = FileSaveCopier.CopyToFolder(_source, "Pesma.mp3", _root + Path.DirectorySeparatorChar);

        Assert.Equal(SaveFileOutcome.AlreadyThere, result.Outcome);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(_source));
    }

    [Fact]
    public void CopyToFolder_FolderIsAFile_Fails()
    {
        var blocked = Path.Combine(_root, "fajl");
        File.WriteAllText(blocked, "x");

        var result = FileSaveCopier.CopyToFolder(_source, "Pesma.mp3", blocked);

        Assert.Equal(SaveFileOutcome.Failed, result.Outcome);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void CopyTo_ReplacesChosenFile()
    {
        var target = Path.Combine(_root, "Izabrano", "Moja pesma.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, [7, 7]);

        var result = FileSaveCopier.CopyTo(_source, target);

        Assert.Equal(SaveFileOutcome.Copied, result.Outcome);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(target));
    }

    [Fact]
    public void CopyTo_SourceItself_DoesNothing()
    {
        var result = FileSaveCopier.CopyTo(_source, _source.ToUpperInvariant());

        Assert.Equal(SaveFileOutcome.AlreadyThere, result.Outcome);
        Assert.Equal([1, 2, 3, 4, 5], File.ReadAllBytes(_source));
    }

    [Fact]
    public void CopyTo_MissingSource_FailsWithoutLeavingFiles()
    {
        var folder = Path.Combine(_root, "Prazno");
        var target = Path.Combine(folder, "Nema.mp3");

        var result = FileSaveCopier.CopyTo(Path.Combine(_root, "nema.mp3"), target);

        Assert.Equal(SaveFileOutcome.Failed, result.Outcome);
        Assert.Empty(Directory.GetFiles(folder));
    }
}
