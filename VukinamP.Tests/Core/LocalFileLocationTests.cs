using VukinamP.Core.Media;

namespace VukinamP.Tests.Core;

public sealed class LocalFileLocationTests
{
    private const string CanonicalPath = @"C:\Music\Song.mp3";

    [Theory]
    [InlineData(@"C:\Music\Song.mp3")]
    [InlineData(@"c:\music\song.mp3")]
    [InlineData(@"C:\MUSIC\SONG.MP3")]
    [InlineData("C:/Music/Song.mp3")]
    [InlineData(@"C:\Music\Rock\..\Song.mp3")]
    [InlineData(@"C:\Music\.\Song.mp3")]
    [InlineData(@"C:\Music\\Song.mp3")]
    [InlineData(@"C:\Music\Song.mp3\")]
    public void FromPath_EquivalentPaths_GiveSameId(string path)
    {
        var expected = LocalFileLocation.FromPath(CanonicalPath).Id;

        Assert.Equal(expected, LocalFileLocation.FromPath(path).Id);
    }

    [Fact]
    public void FromPath_IdIsLowercaseWithFileScheme()
    {
        var id = LocalFileLocation.FromPath(CanonicalPath).Id;

        Assert.Equal(@"file:c:\music\song.mp3", id.Value);
    }

    [Fact]
    public void FromPath_PathKeepsOriginalCasing()
    {
        Assert.Equal(CanonicalPath, LocalFileLocation.FromPath(CanonicalPath).Path);
    }

    [Fact]
    public void FromPath_PathIsNormalized()
    {
        Assert.Equal(CanonicalPath, LocalFileLocation.FromPath("C:/Music/Rock/../Song.mp3/").Path);
    }

    [Fact]
    public void FromPath_DifferentFiles_GiveDifferentIds()
    {
        var first = LocalFileLocation.FromPath(@"C:\Music\Song.mp3").Id;
        var second = LocalFileLocation.FromPath(@"C:\Music\Song.flac").Id;

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("Song.mp3", @"C:\Music")]
    [InlineData("Song.mp3", @"C:\Music\")]
    [InlineData(@"..\Song.mp3", @"C:\Music\Lists")]
    [InlineData("../Song.mp3", @"C:\Music\Lists")]
    [InlineData(@"C:\Music\Song.mp3", @"D:\Other")]
    public void FromPath_WithBaseDirectory_ResolvesToSameId(string path, string baseDirectory)
    {
        var expected = LocalFileLocation.FromPath(CanonicalPath).Id;

        Assert.Equal(expected, LocalFileLocation.FromPath(path, baseDirectory).Id);
    }

    [Theory]
    [InlineData(@"\\Server\Share\Song.mp3")]
    [InlineData(@"\\server\share\song.mp3")]
    [InlineData("//server/share/Song.mp3")]
    public void FromPath_UncPaths_GiveSameId(string path)
    {
        var expected = LocalFileLocation.FromPath(@"\\Server\Share\Song.mp3").Id;

        Assert.Equal(expected, LocalFileLocation.FromPath(path).Id);
    }

    [Theory]
    [InlineData("Song.mp3")]
    [InlineData(@"Music\Song.mp3")]
    [InlineData(@"\Music\Song.mp3")]
    [InlineData("C:Song.mp3")]
    public void FromPath_NotFullyQualified_Throws(string path)
    {
        Assert.Throws<ArgumentException>(() => LocalFileLocation.FromPath(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void FromPath_EmptyPath_Throws(string path)
    {
        Assert.ThrowsAny<ArgumentException>(() => LocalFileLocation.FromPath(path));
    }

    [Fact]
    public void FromPath_RelativeBaseDirectory_Throws()
    {
        Assert.Throws<ArgumentException>(() => LocalFileLocation.FromPath("Song.mp3", "Music"));
    }

    [Fact]
    public void DisplayName_IsFileNameWithoutExtension()
    {
        Assert.Equal("Song", LocalFileLocation.FromPath(CanonicalPath).DisplayName);
    }

    [Fact]
    public void Equality_FollowsId()
    {
        var first = LocalFileLocation.FromPath(@"C:\Music\Song.mp3");
        var second = LocalFileLocation.FromPath("c:/music/song.mp3");

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }
}
