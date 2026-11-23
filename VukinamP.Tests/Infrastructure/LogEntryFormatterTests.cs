using Microsoft.Extensions.Logging;
using VukinamP.Infrastructure.Logging;

namespace VukinamP.Tests.Infrastructure;

/// <summary>Tekst poruke loga: vreme, nivo, nit, kratka kategorija, uvučeni dodatni redovi i izuzetak.</summary>
public sealed class LogEntryFormatterTests
{
    private static readonly DateTimeOffset Time = new(2026, 11, 12, 14, 3, 22, 123, TimeSpan.FromHours(1));
    private static readonly string NewLine = Environment.NewLine;
    private const string Indent = LogEntryFormatter.ContinuationIndent;

    [Fact]
    public void Format_SingleLine_HasTimeLevelThreadAndShortCategory()
    {
        var entry = new LogEntry(Time, LogLevel.Warning, "VukinamP.Playback.Player.PlayerController", 12, "Pesma se preskače.", null);

        Assert.Equal("2026-11-12 14:03:22.123 WRN [12] PlayerController: Pesma se preskače.", LogEntryFormatter.Format(entry));
    }

    [Fact]
    public void Format_MultiLineMessage_ContinuationLinesAreIndented()
    {
        var entry = new LogEntry(Time, LogLevel.Information, "Test", 1, "prvi\ndrugi\r\ntreći\r\n", null);

        var text = LogEntryFormatter.Format(entry);

        Assert.EndsWith("Test: prvi" + NewLine + Indent + "drugi" + NewLine + Indent + "treći", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WithException_AppendsWholeExceptionIndented()
    {
        Exception exception;
        try
        {
            throw new InvalidOperationException("kvar");
        }
        catch (InvalidOperationException caught)
        {
            exception = caught;
        }

        var text = LogEntryFormatter.Format(new LogEntry(Time, LogLevel.Error, "Test", 1, "Nije uspelo.", exception));
        var lines = text.Split(NewLine);

        Assert.Equal("2026-11-12 14:03:22.123 ERR [1] Test: Nije uspelo.", lines[0]);
        Assert.Equal(Indent + "System.InvalidOperationException: kvar", lines[1]);
        Assert.True(lines.Length > 2, "Stack trace treba da bude u logu.");
        Assert.All(lines.Skip(1), line => Assert.StartsWith(Indent, line, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(LogLevel.Trace, "TRC")]
    [InlineData(LogLevel.Debug, "DBG")]
    [InlineData(LogLevel.Information, "INF")]
    [InlineData(LogLevel.Warning, "WRN")]
    [InlineData(LogLevel.Error, "ERR")]
    [InlineData(LogLevel.Critical, "CRT")]
    public void GetLevelCode_ThreeLetters(LogLevel level, string expected) =>
        Assert.Equal(expected, LogEntryFormatter.GetLevelCode(level));

    [Theory]
    [InlineData("VukinamP.Sources.YouTube.YouTubeMediaResolver", "YouTubeMediaResolver")]
    [InlineData("Program", "Program")]
    [InlineData("VukinamP.X.Holder<VukinamP.Y.Item>", "Holder<VukinamP.Y.Item>")]
    [InlineData("Kraj.", "Kraj.")]
    [InlineData("", "")]
    public void GetShortCategory_DropsNamespace(string category, string expected) =>
        Assert.Equal(expected, LogEntryFormatter.GetShortCategory(category));

    [Fact]
    public void CreateLostEntry_IsWarningWithCount()
    {
        var entry = LogEntryFormatter.CreateLostEntry(7, Time);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(LogEntryFormatter.LogCategory, entry.Category);
        Assert.StartsWith("7 poruka loga nije upisano", entry.Message, StringComparison.Ordinal);
    }
}
