using System.Text;
using VukinamP.Tests.Infrastructure;
using VukinamP.Video.Subtitles;

namespace VukinamP.Tests.Video;

public sealed class SubtitleFileTests
{
    private const string Latin = "Ćao, šta ima? Čuješ li đaka sa žutom kapom?";
    private const string Cyrillic = "Здраво, како си? Ђак чује жуту капу.";

    static SubtitleFileTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    [Fact]
    public void Utf8_WithAndWithoutBom()
    {
        Assert.Equal(Latin, SubtitleFile.Decode([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Latin)]));
        Assert.Equal(Latin, SubtitleFile.Decode(Encoding.UTF8.GetBytes(Latin)));
    }

    [Fact]
    public void Utf16_WithBom() =>
        Assert.Equal(Cyrillic, SubtitleFile.Decode([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Cyrillic)]));

    [Fact]
    public void OldLatinCodePage_IsCentralEuropean() =>
        Assert.Equal(Latin, SubtitleFile.Decode(Encoding.GetEncoding(SubtitleFile.CentralEuropeanCodePage).GetBytes(Latin)));

    [Fact]
    public void OldCyrillicCodePage_IsRecognized() =>
        Assert.Equal(Cyrillic, SubtitleFile.Decode(Encoding.GetEncoding(SubtitleFile.CyrillicCodePage).GetBytes(Cyrillic)));

    [Fact]
    public void FindFor_PrefersSameName_ThenLanguageSuffix()
    {
        using var folder = new TempDirectory();
        var video = folder.Combine("Film.mkv");
        Assert.Null(SubtitleFile.FindFor(video));

        File.WriteAllText(folder.Combine("Film.sr.srt"), string.Empty);
        File.WriteAllText(folder.Combine("Film.en.srt"), string.Empty);
        File.WriteAllText(folder.Combine("Film 2.srt"), string.Empty);
        File.WriteAllText(folder.Combine("Film.txt"), string.Empty);
        Assert.Equal(folder.Combine("Film.en.srt"), SubtitleFile.FindFor(video));

        File.WriteAllText(folder.Combine("Film.vtt"), string.Empty);
        Assert.Equal(folder.Combine("Film.vtt"), SubtitleFile.FindFor(video));

        File.WriteAllText(folder.Combine("Film.srt"), string.Empty);
        Assert.Equal(folder.Combine("Film.srt"), SubtitleFile.FindFor(video));
    }

    [Fact]
    public void FindFor_MissingFolder_IsNull() =>
        Assert.Null(SubtitleFile.FindFor(@"Z:\Nema\Ovog\Foldera\Film.mp4"));

    [Fact]
    public void Load_ReadsFileInOldCodePage()
    {
        using var folder = new TempDirectory();
        var path = folder.Combine("Film.srt");
        File.WriteAllBytes(path, Encoding.GetEncoding(SubtitleFile.CentralEuropeanCodePage).GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\n" + Latin + "\r\n"));

        Assert.Equal(Latin, Assert.Single(SubtitleFile.Load(path).Cues).Text);
    }

    [Theory]
    [InlineData("a.srt", true)]
    [InlineData("a.VTT", true)]
    [InlineData("a.ass", false)]
    [InlineData("a.mp4", false)]
    public void IsSubtitleFile(string path, bool expected) => Assert.Equal(expected, SubtitleFile.IsSubtitleFile(path));
}
