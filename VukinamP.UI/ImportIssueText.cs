using VukinamP.Core.Importing;

namespace VukinamP.UI;

/// <summary>
/// Poruka korisniku o izvorima koji nisu dali pesme. Prikazuje se samo ono na šta korisnik može da utiče: folder koji
/// ne može da se pročita i YouTube link koji nije uspeo (uklonjen ili privatan video, nema interneta, "nisi bot").
/// Nepodržani i nestali lokalni fajlovi se preskaču bez poruke.
/// </summary>
public static class ImportIssueText
{
    public const string FolderError = "This folder cannot be read: ";
    public const string LinkNotFound = "This YouTube video or playlist is not available (removed, private or blocked): ";
    public const string LinkUnavailable = "YouTube cannot be reached right now. Check the internet connection and try again.";
    public const string LinkUnreadable = "The answer from YouTube could not be read: ";
    public const string SignInRequired = "YouTube is asking to confirm that you are not a bot. Wait a while (or change the network), then try again.";

    /// <summary>Poruka za probleme koje korisnik treba da vidi; null kad ih nema.</summary>
    public static string? Build(IReadOnlyList<TrackImportIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);

        var lines = new List<string>();
        var unreadableFolders = issues
            .Where(issue => issue.Problem == TrackImportProblem.Unreadable && IsLocal(issue.Source))
            .Select(issue => issue.Source)
            .ToList();
        if (unreadableFolders.Count > 0)
        {
            lines.Add(FolderError + string.Join(Environment.NewLine, unreadableFolders));
        }

        if (issues.Any(issue => issue.Problem == TrackImportProblem.SignInRequired))
        {
            lines.Add(SignInRequired);
        }

        foreach (var issue in issues.Where(issue => !IsLocal(issue.Source)))
        {
            switch (issue.Problem)
            {
                case TrackImportProblem.NotFound:
                    lines.Add(LinkNotFound + issue.Source + DetailSuffix(issue));
                    break;
                case TrackImportProblem.Unavailable:
                    lines.Add(LinkUnavailable + DetailSuffix(issue));
                    break;
                case TrackImportProblem.Unreadable:
                    lines.Add(LinkUnreadable + issue.Source + DetailSuffix(issue));
                    break;
            }
        }

        return lines.Count == 0 ? null : string.Join(Environment.NewLine + Environment.NewLine, lines.Distinct());
    }

    private static bool IsLocal(string source) => Path.IsPathFullyQualified(source);

    private static string DetailSuffix(TrackImportIssue issue) =>
        string.IsNullOrWhiteSpace(issue.Detail) ? string.Empty : Environment.NewLine + "(" + issue.Detail + ")";
}
