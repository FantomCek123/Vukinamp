using VukinamP.UI.Errors;

namespace VukinamP.Tests.UI;

/// <summary>Poruke korisniku o neočekivanim greškama: razlog u jednom redu, šta plejer radi dalje i gde je log.</summary>
public sealed class ErrorTextTests
{
    private const string Logs = @"C:\Users\Test\AppData\Local\VukinamP\logs";
    private static readonly string NewLine = Environment.NewLine;

    [Fact]
    public void GetReason_UnwrapsAggregate_AndEndsWithPeriod()
    {
        var exception = new AggregateException(new InvalidOperationException("The device is not ready"));

        Assert.Equal("The device is not ready.", ErrorText.GetReason(exception));
    }

    [Fact]
    public void GetReason_MultiLineMessage_BecomesOneLine()
    {
        var exception = new IOException("Disk is full.\r\n  Free some space\n");

        Assert.Equal("Disk is full. Free some space.", ErrorText.GetReason(exception));
    }

    [Fact]
    public void GetReason_EmptyMessage_UsesTypeName() =>
        Assert.Equal("CustomException.", ErrorText.GetReason(new CustomException()));

    [Fact]
    public void Unexpected_SaysPlayerKeepsRunning_AndWhereTheLogIs()
    {
        var text = ErrorText.Unexpected(new InvalidOperationException("Bad state."), Logs);

        Assert.StartsWith("Something went wrong: Bad state.", text, StringComparison.Ordinal);
        Assert.Contains("VukinamP will keep running.", text, StringComparison.Ordinal);
        Assert.EndsWith("Details were written to the log:" + NewLine + Logs, text, StringComparison.Ordinal);
        Assert.DoesNotContain(" at ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Fatal_SaysWhetherSessionWasSaved()
    {
        var exception = new InvalidOperationException("Crash");

        Assert.Contains("Your playlists and the session were saved.", ErrorText.Fatal(exception, sessionSaved: true, Logs), StringComparison.Ordinal);
        Assert.Contains("The last saved session will be restored", ErrorText.Fatal(exception, sessionSaved: false, Logs), StringComparison.Ordinal);
        Assert.StartsWith("VukinamP has to close because of an unexpected error: Crash.", ErrorText.Fatal(exception, true, Logs), StringComparison.Ordinal);
    }

    [Fact]
    public void StartupFailed_WithoutLogFolder_HasNoLogHint()
    {
        var text = ErrorText.StartupFailed(new UnauthorizedAccessException("Access denied."), logsDirectory: null);

        Assert.Equal("VukinamP could not start: Access denied.", text);
    }

    [Fact]
    public void PausedAfterFailures_HasCountAndLogHint()
    {
        var text = ErrorText.PausedAfterFailures(5, Logs);

        Assert.StartsWith("Playback paused: 5 tracks in a row could not be played.", text, StringComparison.Ordinal);
        Assert.Contains("YouTube", text, StringComparison.Ordinal);
        Assert.EndsWith("The reason for each track was written to the log:" + NewLine + Logs, text, StringComparison.Ordinal);
    }

    private sealed class CustomException : Exception
    {
        public CustomException()
            : base(" ")
        {
        }
    }
}
