using System.Collections.Immutable;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

/// <summary>
/// Filter plejliste: ceo tekst (i razmaci) u nazivu kakav se vidi u listi, bez razlike slova i kvačica.
/// </summary>
public sealed class PlaylistFilterTests
{
    private static readonly Track Balasevic = Song("01 x") with { Artist = "Đorđe Balašević", Title = "Ratnik paorske bune" };
    private static readonly Track Queen = Song("02 y") with { Artist = "Queen", Title = "All Dead, All Dead" };
    private static readonly Track Small = Song("Smallville theme");
    private static readonly Track NoTags = Song("Ćevapi blues");

    private static readonly ImmutableArray<Track> Tracks = [Balasevic, Queen, Small, NoTags];

    [Theory]
    [InlineData("queen", new[] { "02 y" })]
    [InlineData("ALL DEAD", new[] { "02 y" })]
    [InlineData("balasevic - ratnik", new[] { "01 x" })]
    [InlineData("dorde", new[] { "01 x" })]
    [InlineData("cevapi", new[] { "Ćevapi blues" })]
    [InlineData("all", new[] { "02 y", "Smallville theme" })]
    [InlineData("all ", new[] { "02 y" })]
    [InlineData(" all", new[] { "02 y" })]
    [InlineData("dorde ratnik", new string[0])]
    public void Filter_IsWholeTextInShownName_SpacesCount(string text, string[] expected) =>
        Assert.Equal(expected, PlaylistFilter.Apply(Tracks, text).Select(FileName));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyFilter_ReturnsSameArray(string? text)
    {
        Assert.False(PlaylistFilter.IsActive(text));
        Assert.Equal(Tracks, PlaylistFilter.Apply(Tracks, text));
        Assert.True(PlaylistFilter.Matches(Queen, text));
    }

    [Fact]
    public void OnlySpace_IsAFilterToo()
    {
        Assert.True(PlaylistFilter.IsActive(" "));
        Assert.Equal(4, PlaylistFilter.Apply(Tracks, " ").Length);
        Assert.Empty(PlaylistFilter.Apply(Tracks, "  "));
    }

    [Fact]
    public void Matches_SingleTrack()
    {
        Assert.True(PlaylistFilter.Matches(Queen, "dead, all"));
        Assert.False(PlaylistFilter.Matches(Queen, "abba"));
    }

    private static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    private static string FileName(Track track) => ((LocalFileLocation)track.Location).DisplayName;
}
