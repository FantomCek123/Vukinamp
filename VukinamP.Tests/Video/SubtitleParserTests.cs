using VukinamP.Video.Subtitles;

namespace VukinamP.Tests.Video;

public sealed class SubtitleParserTests
{
    [Fact]
    public void SubRip_ReadsCues_WithLines()
    {
        var track = SubtitleParser.Parse("1\r\n00:00:01,000 --> 00:00:04,500\r\nPrvi red\r\nDrugi red\r\n\r\n2\r\n00:01:02,250 --> 00:01:03,000\r\nJoš jedan\r\n");

        Assert.Equal(2, track.Count);
        Assert.Equal(new SubtitleCue(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4.5), "Prvi red\nDrugi red"), track.Cues[0]);
        Assert.Equal(TimeSpan.FromSeconds(62.25), track.Cues[1].Start);
        Assert.Equal("Još jedan", track.Cues[1].Text);
    }

    [Fact]
    public void WebVtt_SkipsHeaderAndNotes_AndCueSettings()
    {
        var track = SubtitleParser.Parse("WEBVTT\n\nNOTE ovo je komentar\n\nintro\n00:01.000 --> 00:02.500 align:start position:10%\n<c.yellow>Zdravo</c>\n\n00:00:03.000 --> 00:00:04.000\nSvete\n");

        Assert.Equal(2, track.Count);
        Assert.Equal(new SubtitleCue(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2.5), "Zdravo"), track.Cues[0]);
        Assert.Equal("Svete", track.Cues[1].Text);
    }

    [Fact]
    public void Tags_AreRemoved()
    {
        var track = SubtitleParser.Parse("1\n00:00:01,000 --> 00:00:02,000\n{\\an8}<i>Kurziv</i> i <font color=\"#ffff00\">boja</font>\n");

        Assert.Equal("Kurziv i boja", Assert.Single(track.Cues).Text);
    }

    [Fact]
    public void MissingBlankLine_BetweenBlocks_StillSplitsThem()
    {
        var track = SubtitleParser.Parse("1\n00:00:01,000 --> 00:00:02,000\nPrvi\n2\n00:00:03,000 --> 00:00:04,000\nDrugi\n");

        Assert.Equal(["Prvi", "Drugi"], track.Cues.Select(cue => cue.Text));
    }

    [Fact]
    public void BrokenBlocks_AreSkipped()
    {
        var track = SubtitleParser.Parse("1\n00:00:xx,000 --> 00:00:02,000\nLoše vreme\n\n2\n00:00:03,000 --> 00:00:04,000\n\n3\n00:00:05,000 --> 00:00:06,000\nDobar\n");

        Assert.Equal("Dobar", Assert.Single(track.Cues).Text);
    }

    [Theory]
    [InlineData("00:00:01,000", 1000)]
    [InlineData("01:02:03.456", 3_723_456)]
    [InlineData("02:03.5", 123_500)]
    [InlineData("00:00:01,12345", 1123)]
    [InlineData("00:00:07", 7000)]
    public void Time_Formats(string text, int milliseconds)
    {
        Assert.True(SubtitleParser.TryParseTime(text, out var time));
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), time);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("a:b:c")]
    [InlineData("1:2:3:4")]
    public void Time_Invalid(string text) => Assert.False(SubtitleParser.TryParseTime(text, out _));
}
