using System.Text;
using VukinamP.Tests.Infrastructure;
using VukinamP.Video.Subtitles;

namespace VukinamP.Tests.Video;

public sealed class LyricsParserTests
{
    [Fact]
    public void Lines_LastUntilTheNext_EmptyLineEndsTheVerse()
    {
        var track = LyricsParser.Parse("""
            [ar:Izvođač]
            [ti:Pesma]
            [00:01.00]Prvi stih
            [00:04.50] Drugi <00:05.00>stih
            [00:08.00]
            [00:10.00]Treći stih
            """);

        Assert.Equal("Prvi stih", track.GetText(TimeSpan.FromSeconds(2)));
        Assert.Equal("Drugi stih", track.GetText(TimeSpan.FromSeconds(6)));
        Assert.Null(track.GetText(TimeSpan.FromSeconds(9)));
        Assert.Equal("Treći stih", track.GetText(TimeSpan.FromSeconds(15)));
        Assert.Null(track.GetText(TimeSpan.FromSeconds(10) + LyricsParser.LastLineDuration + TimeSpan.FromMilliseconds(1)));
        Assert.Null(track.GetText(TimeSpan.FromSeconds(0.5)));
    }

    [Fact]
    public void SeveralTimesForOneLine_AndUnsortedLines()
    {
        var track = LyricsParser.Parse("""
            [00:20.00][00:02.00]Refren
            [00:10.00]Strofa
            """);

        Assert.Equal("Refren", track.GetText(TimeSpan.FromSeconds(3)));
        Assert.Equal("Strofa", track.GetText(TimeSpan.FromSeconds(11)));
        Assert.Equal("Refren", track.GetText(TimeSpan.FromSeconds(21)));
    }

    [Fact]
    public void Offset_MovesLinesEarlier()
    {
        var track = LyricsParser.Parse("""
            [offset:+500]
            [00:02.00]Stih
            [00:05.00]Kraj
            """);

        Assert.Equal("Stih", track.GetText(TimeSpan.FromSeconds(1.6)));
        Assert.Null(track.GetText(TimeSpan.FromSeconds(1.4)));
    }

    [Fact]
    public void LrcFile_NextToSong_IsFound_AndRead()
    {
        using var folder = new TempDirectory();
        File.WriteAllText(folder.Combine("Pesma.lrc"), "[00:01.00]Stih iz fajla", Encoding.UTF8);
        var song = folder.Combine("Pesma.mp3");

        var found = SubtitleFile.FindFor(song);

        Assert.Equal(folder.Combine("Pesma.lrc"), found);
        Assert.True(SubtitleFile.IsSubtitleFile(found!));
        Assert.Equal("Stih iz fajla", SubtitleFile.Load(found!).GetText(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void ChosenEncoding_OverridesTheGuess_ButNotTheBom()
    {
        // "ovo šđ" u Windows-1250; pogađanje daje 1250 (većina slova je ASCII), a zadata 1252 druga slova.
        byte[] centralEuropean = [.. "ovo "u8, 0x9A, 0xF0];

        Assert.Equal("ovo šđ", SubtitleFile.Decode(centralEuropean));
        Assert.Equal("ovo šð", SubtitleFile.Decode(centralEuropean, SubtitleEncoding.Western));
        Assert.Equal("љђ", SubtitleFile.Decode([0x9A, 0x90], SubtitleEncoding.Cyrillic));
        Assert.Equal("č", SubtitleFile.Decode([0xEF, 0xBB, 0xBF, 0xC4, 0x8D], SubtitleEncoding.Cyrillic));
    }
}
