using VukinamP.UI.Instances;

namespace VukinamP.Tests.UI.Instances;

public sealed class CommandLineSourcesTests
{
    private const string WorkingDirectory = @"C:\Muzika";

    [Fact]
    public void FullPath_Unchanged()
    {
        Assert.Equal([@"D:\Album\01 Pesma.mp3"], CommandLineSources.Normalize([@"D:\Album\01 Pesma.mp3"], WorkingDirectory));
    }

    [Fact]
    public void RelativePath_FromWorkingDirectory()
    {
        Assert.Equal(
            [@"C:\Muzika\Album\01.flac", @"C:\Ostalo\02.mp3"],
            CommandLineSources.Normalize([@"Album\01.flac", @"..\Ostalo\02.mp3"], WorkingDirectory));
    }

    [Fact]
    public void Link_Unchanged()
    {
        const string Link = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123";

        Assert.Equal([Link], CommandLineSources.Normalize([Link], WorkingDirectory));
    }

    [Fact]
    public void QuotesAndBlanks_Removed()
    {
        Assert.Equal(
            [@"D:\Album\a.mp3"],
            CommandLineSources.Normalize(["", "  ", "\"D:\\Album\\a.mp3\"", "\"\""], WorkingDirectory));
    }

    [Fact]
    public void InvalidPath_KeptForImporterToReport()
    {
        const string Invalid = "D:\\a\0b.mp3";

        Assert.Equal([Invalid], CommandLineSources.Normalize([Invalid], WorkingDirectory));
    }
}
