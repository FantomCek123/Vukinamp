using System.Windows.Forms;
using VukinamP.Core.Importing;
using VukinamP.UI;

namespace VukinamP.Tests.UI;

/// <summary>Poruke o neuspelom uvozu i linkovi prevučeni iz pregledača.</summary>
public sealed class ImportIssueTextTests
{
    private const string Link = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
    private const string DroppedPath = @"C:\Muzika\pesma.mp3";

    private static readonly string[] DroppedPaths = [DroppedPath];

    [Fact]
    public void MissingAndUnsupportedLocalFiles_AreSilent()
    {
        var issues = new[]
        {
            new TrackImportIssue(@"C:\Muzika\nestao.mp3", TrackImportProblem.NotFound),
            new TrackImportIssue(@"C:\Muzika\tekst.txt", TrackImportProblem.Unsupported),
            new TrackImportIssue("https://example.com/a.mp3", TrackImportProblem.Unsupported),
        };

        Assert.Null(ImportIssueText.Build(issues));
    }

    [Fact]
    public void UnreadableFolder_IsReported()
    {
        var message = ImportIssueText.Build([new TrackImportIssue(@"C:\Zaključano", TrackImportProblem.Unreadable)]);

        Assert.Equal(ImportIssueText.FolderError + @"C:\Zaključano", message);
    }

    [Fact]
    public void YouTubeProblems_AreReportedWithDetail()
    {
        var message = ImportIssueText.Build(
        [
            new TrackImportIssue(Link, TrackImportProblem.NotFound, "yt-dlp: Private video"),
            new TrackImportIssue(Link + "&x=1", TrackImportProblem.Unavailable, "yt-dlp: getaddrinfo failed"),
        ]);

        Assert.NotNull(message);
        Assert.Contains(ImportIssueText.LinkNotFound + Link, message, StringComparison.Ordinal);
        Assert.Contains("(yt-dlp: Private video)", message, StringComparison.Ordinal);
        Assert.Contains(ImportIssueText.LinkUnavailable, message, StringComparison.Ordinal);
        Assert.Contains("(yt-dlp: getaddrinfo failed)", message, StringComparison.Ordinal);
    }

    [Fact]
    public void SignInRequired_IsReportedOnce()
    {
        var message = ImportIssueText.Build(
        [
            new TrackImportIssue(Link, TrackImportProblem.SignInRequired, "a"),
            new TrackImportIssue(Link + "&x=1", TrackImportProblem.SignInRequired, "b"),
        ]);

        Assert.Equal(ImportIssueText.SignInRequired, message);
    }

    [Fact]
    public void Links_FromText_OnePerLine()
    {
        var links = DroppedFiles.GetLinks($"  {Link}  \r\nnot a link\r\n\r\nftp://x/y\nhttp://youtu.be/dQw4w9WgXcQ");

        Assert.Equal([Link, "http://youtu.be/dQw4w9WgXcQ"], links);
    }

    [Fact]
    public void DroppedText_GivesLinks_DroppedFilesWin()
    {
        var text = new DataObject(DataFormats.UnicodeText, Link);
        Assert.True(DroppedFiles.HasFiles(text));
        Assert.Equal([Link], DroppedFiles.GetPaths(text));

        var files = new DataObject();
        files.SetData(DataFormats.FileDrop, DroppedPaths);
        files.SetData(DataFormats.UnicodeText, Link);
        Assert.Equal(DroppedPaths, DroppedFiles.GetPaths(files));

        Assert.False(DroppedFiles.HasFiles(new DataObject(DataFormats.UnicodeText, "just text")));
        Assert.False(DroppedFiles.HasFiles(null));
    }
}
