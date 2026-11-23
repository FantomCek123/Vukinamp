using VukinamP.Sources.Folders;

namespace VukinamP.Tests.Sources;

public sealed class NaturalFileNameComparerTests
{
    private static readonly NaturalFileNameComparer Comparer = NaturalFileNameComparer.Instance;

    [Theory]
    [InlineData("2.mp3", "10.mp3")]
    [InlineData("Pesma 9.mp3", "Pesma 10.mp3")]
    [InlineData("a.mp3", "B.mp3")]
    [InlineData("01 - x.mp3", "1 - y.mp3")]
    [InlineData("Track", "Track 1")]
    [InlineData("99999999999999999999.mp3", "100000000000000000000.mp3")]
    public void Compare_FirstGoesBeforeSecond(string first, string second)
    {
        Assert.True(Comparer.Compare(first, second) < 0);
        Assert.True(Comparer.Compare(second, first) > 0);
    }

    [Fact]
    public void Compare_SameNameDifferentCase_IsStable()
    {
        Assert.NotEqual(0, Comparer.Compare("pesma.mp3", "PESMA.mp3"));
        Assert.Equal(0, Comparer.Compare("pesma.mp3", "pesma.mp3"));
    }

    [Fact]
    public void Compare_LeadingZerosOnly_SmallerNumberOfZerosFirst()
    {
        Assert.True(Comparer.Compare("1.mp3", "01.mp3") < 0);
    }

    [Fact]
    public void Compare_Null_GoesFirst()
    {
        Assert.True(Comparer.Compare(null, "a") < 0);
        Assert.True(Comparer.Compare("a", null) > 0);
        Assert.Equal(0, Comparer.Compare(null, null));
    }

    [Fact]
    public void CompareFileNames_IgnoresExtensionFirst()
    {
        Assert.True(Comparer.CompareFileNames(@"C:\M\Track.mp3", @"C:\M\Track 1.flac") < 0);
        Assert.True(Comparer.CompareFileNames(@"C:\M\Track.flac", @"C:\M\Track.mp3") < 0);
    }

    [Fact]
    public void Sort_OrdersAlbumLikeExplorer()
    {
        string[] names = ["10 - j.mp3", "1 - a.mp3", "3 - c.mp3", "2 - b.mp3", "11 - k.mp3"];

        Array.Sort(names, Comparer);

        Assert.Equal(["1 - a.mp3", "2 - b.mp3", "3 - c.mp3", "10 - j.mp3", "11 - k.mp3"], names);
    }

    [Fact]
    public void OrderPaths_ByFileNameLikeExplorer_SkipsBlank()
    {
        var ordered = Comparer.OrderPaths([@"C:\B\10 x.mp3", " ", @"C:\A\9 y.mp3", @"D:\Album"]);

        Assert.Equal([@"C:\A\9 y.mp3", @"C:\B\10 x.mp3", @"D:\Album"], ordered);
    }
}
