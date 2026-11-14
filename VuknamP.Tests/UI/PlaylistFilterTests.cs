using System.Collections.Immutable;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.UI.PlaylistWindow;

namespace VuknamP.Tests.UI;

/// <summary>Filter plejliste (korak 31b): naslov ili izvođač, sve reči, bez razlike slova i kvačica.</summary>
public sealed class PlaylistFilterTests
{
    private static readonly Track Balasevic = Song("01 x") with { Artist = "Đorđe Balašević", Title = "Ratnik paorske bune" };
    private static readonly Track Queen = Song("02 y") with { Artist = "Queen", Title = "Bohemian Rhapsody" };
    private static readonly Track NoTags = Song("Ćevapi blues");

    private static readonly ImmutableArray<Track> Tracks = [Balasevic, Queen, NoTags];

    [Theory]
    [InlineData("queen", new[] { "02 y" })]
    [InlineData("RHAPSODY", new[] { "02 y" })]
    [InlineData("dorde ratnik", new[] { "01 x" })]
    [InlineData("balasevic", new[] { "01 x" })]
    [InlineData("cevapi", new[] { "Ćevapi blues" })]
    [InlineData("queen ratnik", new string[0])]
    [InlineData("b", new[] { "01 x", "02 y", "Ćevapi blues" })]
    public void Filter_MatchesTitleOrArtist_AllWords(string text, string[] expected) =>
        Assert.Equal(expected, PlaylistFilter.Apply(Tracks, text).Select(FileName));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyFilter_ReturnsSameArray(string? text)
    {
        Assert.False(PlaylistFilter.IsActive(text));
        Assert.Equal(Tracks, PlaylistFilter.Apply(Tracks, text));
        Assert.True(PlaylistFilter.Matches(Queen, text));
    }

    [Fact]
    public void Matches_SingleTrack()
    {
        Assert.True(PlaylistFilter.Matches(Queen, "bohemian"));
        Assert.False(PlaylistFilter.Matches(Queen, "abba"));
    }

    private static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    private static string FileName(Track track) => ((LocalFileLocation)track.Location).DisplayName;
}
