using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Matching;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>Sintaksa pretrage (kao u Everything-u), prekidači i filteri sopstvenog indeksa.</summary>
public sealed class SearchMatchingTests
{
    private const string Music = @"C:\Muzika\Rock";

    private static FileSearchOptions Default => default;

    [Theory]
    [InlineData("", "Song.mp3", true)]
    [InlineData("song", "My Song.mp3", true)]
    [InlineData("SONG", "my song.mp3", true)]
    [InlineData("rock", "Song.mp3", false)]
    [InlineData("my song", "My Song.mp3", true)]
    [InlineData("song my", "My Song.mp3", true)]
    [InlineData("my other", "My Song.mp3", false)]
    public void Terms_AreAndedSubstrings_IgnoringCase(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name));

    [Theory]
    [InlineData("abba | queen", "Queen - Bohemian.mp3", true)]
    [InlineData("abba|queen", "ABBA - SOS.mp3", true)]
    [InlineData("abba | queen", "Toto - Africa.mp3", false)]
    [InlineData("live abba|queen", "Queen Live.mp3", true)]
    [InlineData("live abba|queen", "Queen Studio.mp3", false)]
    public void Or_BindsTighterThanSpace(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name));

    [Theory]
    [InlineData("!live", "Queen Live.mp3", false)]
    [InlineData("!live", "Queen Studio.mp3", true)]
    [InlineData("queen !live", "Queen Studio.mp3", true)]
    [InlineData("\"my song\"", "My Song.mp3", true)]
    [InlineData("\"song my\"", "My Song.mp3", false)]
    [InlineData("\"a|b\"", "x a|b y.txt", true)]
    [InlineData("\"!x\"", "a !x b.txt", true)]
    public void NotAndQuotes(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name));

    [Theory]
    [InlineData("*.mp3", "Song.mp3", true)]
    [InlineData("*.mp3", "Song.mp3.txt", false)]
    [InlineData("s?ng.mp3", "Sung.mp3", true)]
    [InlineData("s?ng", "Sung.mp3", false)]
    [InlineData("*song*", "My Song (Live).mp3", true)]
    [InlineData("0?-*", "01-Intro.flac", true)]
    public void Wildcards_MatchWholeName(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name));

    [Theory]
    [InlineData("cevapi", "Ćevapi i čorba.mp3", true)]
    [InlineData("corba", "Ćevapi i čorba.mp3", true)]
    [InlineData("dorde", "Đorđe Balašević - Ratnik.mp3", true)]
    [InlineData("balasevic", "Đorđe Balašević - Ratnik.mp3", true)]
    [InlineData("beyonce", "Beyoncé - Halo.mp3", true)]
    [InlineData("ÉLAN", "élan vital.mp3", true)]
    public void Diacritics_IgnoredByDefault(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name));

    [Fact]
    public void Diacritics_InDecomposedName_AlsoIgnored() =>
        Assert.True(Match("beyonce", "Beyonce\u0301.mp3"));

    [Fact]
    public void MatchDiacritics_DistinguishesAccentedLetters()
    {
        var options = Default with { MatchDiacritics = true };

        Assert.False(Match("cevapi", "Ćevapi.mp3", options));
        Assert.True(Match("ćevapi", "Ćevapi.mp3", options));
    }

    [Fact]
    public void MatchCase_DistinguishesCase()
    {
        var options = Default with { MatchCase = true };

        Assert.False(Match("abba", "ABBA - SOS.mp3", options));
        Assert.True(Match("ABBA", "ABBA - SOS.mp3", options));
    }

    [Theory]
    [InlineData("love", "Love Me Do.mp3", true)]
    [InlineData("love", "Lovely Day.mp3", false)]
    [InlineData("love", "I-love-you.mp3", true)]
    [InlineData("me do", "Love Me Do.mp3", true)]
    public void MatchWholeWord_RequiresWordBoundaries(string text, string name, bool expected) =>
        Assert.Equal(expected, Match(text, name, Default with { MatchWholeWord = true }));

    [Fact]
    public void BackslashTerm_MatchesPath_WithoutMatchPathOption()
    {
        Assert.True(Match(@"muzika\", "Song.mp3"));
        Assert.True(Match(@"rock\song", "Song.mp3"));
        Assert.False(Match(@"jazz\", "Song.mp3"));
    }

    [Fact]
    public void MatchPath_SearchesWholePath()
    {
        Assert.False(Match("rock", "Song.mp3"));
        Assert.True(Match("rock", "Song.mp3", Default with { MatchPath = true }));
        Assert.True(Match("path:rock", "Song.mp3"));
    }

    [Fact]
    public void Wildcard_WithBackslash_MatchesWholePath()
    {
        Assert.True(Match(@"c:\muzika\*\*.mp3", "Song.mp3"));
        Assert.False(Match(@"c:\muzika\*.flac", "Song.mp3"));
    }

    [Theory]
    [InlineData("ext:mp3", "Song.MP3", false, true)]
    [InlineData("ext:mp3;flac", "Song.flac", false, true)]
    [InlineData("ext:.flac", "Song.flac", false, true)]
    [InlineData("ext:mp3", "Song.wav", false, false)]
    [InlineData("ext:mp3", "Album.mp3", true, false)]
    [InlineData("ext:", "README", false, true)]
    [InlineData("ext:", "Song.mp3", false, false)]
    [InlineData("file:", "Song.mp3", false, true)]
    [InlineData("file:", "Album", true, false)]
    [InlineData("folder:", "Album", true, true)]
    [InlineData("folder:alb", "Album", true, true)]
    [InlineData("folder:xyz", "Album", true, false)]
    [InlineData("\"ext:mp3\"", "Song.mp3", false, false)]
    [InlineData("foo:bar", "a foo:bar b", false, true)]
    public void Functions(string text, string name, bool isFolder, bool expected) =>
        Assert.Equal(expected, Match(text, name, Default, isFolder: isFolder));

    [Theory]
    [InlineData("parent:\"C:\\Muzika\\Rock\"", true)]
    [InlineData("parent:\"c:\\muzika\\rock\\\"", true)]
    [InlineData("parent:\"C:\\Muzika\"", false)]
    [InlineData("parent:\"C:\\Muzika\\Ro\"", false)]
    public void Parent_MatchesOnlyDirectContents(string text, bool expected) =>
        Assert.Equal(expected, Match(text, "Song.mp3"));

    [Fact]
    public void Parent_OfDrive()
    {
        var query = new FileSearchQuery("parent:\"C:\\\"", FileSearchFilter.Everything, default, FileSearchSort.Default);
        Assert.True(CompiledSearch.TryCompile(query, out var search, out _));

        Assert.True(search.IsMatch("C:", "Muzika", isFolder: true));
        Assert.False(search.IsMatch(@"C:\Muzika", "Rock", isFolder: true));
    }

    [Fact]
    public void Regex_UsesWholeText_AndRespectsCase()
    {
        var options = Default with { Regex = true };

        Assert.True(Match(@"^0\d .*\.mp3$", "07 Song.mp3", options));
        Assert.False(Match(@"^0\d .*\.mp3$", "Song 07.mp3", options));
        Assert.True(Match("ABBA|queen", "abba - sos.mp3", options));
        Assert.False(Match("ABBA", "abba.mp3", options with { MatchCase = true }));
    }

    [Fact]
    public void RegexFunction_CombinesWithOtherTerms()
    {
        Assert.True(Match("regex:^0[1-3] live", "02 Live.mp3"));
        Assert.False(Match("regex:^0[1-3] live", "05 Live.mp3"));
    }

    [Fact]
    public void Regex_WithBackreference_FallsBackToBacktracking() =>
        Assert.True(Match(@"(\w)\1", "Hello.mp3", Default with { Regex = true }));

    [Fact]
    public void InvalidRegex_GivesErrorInsteadOfException()
    {
        var query = new FileSearchQuery("([unclosed", FileSearchFilter.Everything, Default with { Regex = true }, FileSearchSort.Default);

        Assert.False(CompiledSearch.TryCompile(query, out var search, out var error));
        Assert.Null(search);
        Assert.StartsWith("Invalid regular expression", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(FileSearchFilter.Audio, "Song.mp3", false, true)]
    [InlineData(FileSearchFilter.Audio, "Song.FLAC", false, true)]
    [InlineData(FileSearchFilter.Audio, "Song.ogg", false, true)]
    [InlineData(FileSearchFilter.Audio, "Clip.mp4", false, false)]
    [InlineData(FileSearchFilter.Audio, "Album", true, false)]
    [InlineData(FileSearchFilter.Video, "Clip.mp4", false, true)]
    [InlineData(FileSearchFilter.Picture, "Cover.jpg", false, true)]
    [InlineData(FileSearchFilter.Document, "Notes.pdf", false, true)]
    [InlineData(FileSearchFilter.Compressed, "Pack.zip", false, true)]
    [InlineData(FileSearchFilter.Executable, "Setup.exe", false, true)]
    [InlineData(FileSearchFilter.Folder, "Album", true, true)]
    [InlineData(FileSearchFilter.Folder, "Song.mp3", false, false)]
    [InlineData(FileSearchFilter.Everything, "anything.xyz", false, true)]
    [InlineData(FileSearchFilter.Everything, "Album", true, true)]
    public void Filters(FileSearchFilter filter, string name, bool isFolder, bool expected) =>
        Assert.Equal(expected, Match(string.Empty, name, Default, filter, isFolder));

    [Fact]
    public void FilterAndText_BothMustMatch()
    {
        Assert.True(Match("song", "Song.mp3", Default, FileSearchFilter.Audio));
        Assert.False(Match("song", "Song.txt", Default, FileSearchFilter.Audio));
    }

    [Fact]
    public void EmptyText_WithEverythingFilter_MatchesEverything()
    {
        var query = new FileSearchQuery("   ", FileSearchFilter.Everything, Default, FileSearchSort.Default);

        Assert.True(CompiledSearch.TryCompile(query, out var search, out _));
        Assert.True(search.MatchesEverything);
    }

    private static bool Match(
        string text,
        string name,
        FileSearchOptions options = default,
        FileSearchFilter filter = FileSearchFilter.Everything,
        bool isFolder = false)
    {
        var query = new FileSearchQuery(text, filter, options, FileSearchSort.Default);
        Assert.True(CompiledSearch.TryCompile(query, out var search, out var error), error);
        return search.IsMatch(Music, name, isFolder);
    }
}
