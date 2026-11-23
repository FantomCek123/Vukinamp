using System.Globalization;
using VukinamP.Sources.FileSearch;
using VukinamP.UI.SearchWindow;

namespace VukinamP.Tests.UI.SearchWindow;

public sealed class SearchTextTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData(0L, "0 KB")]
    [InlineData(1L, "1 KB")]
    [InlineData(1024L, "1 KB")]
    [InlineData(1025L, "2 KB")]
    [InlineData(4_621_000L, "4,513 KB")]
    [InlineData(null, "")]
    public void Size_IsKilobytesRoundedUp_LikeEverything(long? size, string expected) =>
        InEnglish(() => Assert.Equal(expected, SearchText.FormatSize(size)));

    [Theory]
    [InlineData(0, "0 objects")]
    [InlineData(1, "1 object")]
    [InlineData(16_210, "16,210 objects")]
    public void ObjectCount(int count, string expected) =>
        InEnglish(() => Assert.Equal(expected, SearchText.FormatObjectCount(count)));

    [Fact]
    public void Selection_WithAndWithoutSize() =>
        InEnglish(() =>
        {
            Assert.Equal("1 object selected", SearchText.FormatSelection(1, null));
            Assert.Equal("1 object selected", SearchText.FormatSelection(1, 0));
            Assert.Equal("3 objects selected, 4.36 MB", SearchText.FormatSelection(3, 4_571_791));
        });

    [Theory]
    [InlineData(512L, "512 bytes")]
    [InlineData(2048L, "2 KB")]
    [InlineData(1_610_612_736L, "1.5 GB")]
    public void Bytes(long bytes, string expected) =>
        InEnglish(() => Assert.Equal(expected, SearchText.FormatBytes(bytes)));

    [Fact]
    public void Date_IsLocalShortDateAndTime() =>
        InEnglish(() =>
        {
            var utc = new DateTime(2026, 11, 13, 21, 36, 0, DateTimeKind.Utc);

            Assert.Equal(utc.ToLocalTime().ToString("g", English), SearchText.FormatDate(utc));
            Assert.Equal(string.Empty, SearchText.FormatDate(null));
        });

    [Fact]
    public void Title_StartsWithSearchText_LikeEverything()
    {
        Assert.Equal("VukinamP Search", SearchText.FormatTitle("  "));
        Assert.Equal("abba - VukinamP Search", SearchText.FormatTitle(" abba "));
    }

    [Fact]
    public void Status_ShowsOnlyWhatIsNotReady() =>
        InEnglish(() =>
        {
            Assert.Equal(string.Empty, SearchText.FormatStatus(null));
            Assert.Equal(string.Empty, SearchText.FormatStatus(new(FileSearchBackend.Everything, FileSearchState.Ready, 0, 0)));
            Assert.Equal("Waiting for Everything…", SearchText.FormatStatus(new(FileSearchBackend.Everything, FileSearchState.Loading, 0, 0)));
            Assert.Equal("Loading the index…", SearchText.FormatStatus(new(FileSearchBackend.BuiltInIndex, FileSearchState.Loading, 0, 0)));
            Assert.Equal("Indexing… 123,456", SearchText.FormatStatus(new(FileSearchBackend.BuiltInIndex, FileSearchState.Indexing, 123_456, 0)));
            Assert.Equal(string.Empty, SearchText.FormatStatus(new(FileSearchBackend.BuiltInIndex, FileSearchState.Ready, 500_000, 0)));
        });

    [Fact]
    public void Filter_IsHiddenForEverything()
    {
        Assert.Equal(string.Empty, SearchText.FormatFilter(FileSearchFilter.Everything));
        Assert.Equal("Audio", SearchText.FormatFilter(FileSearchFilter.Audio));
    }

    private static void InEnglish(Action action)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = English;
        try
        {
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
