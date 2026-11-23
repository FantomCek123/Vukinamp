using System.Globalization;
using System.Text;

namespace VukinamP.UI.Saving;

/// <summary>Natpisi za Ctrl+S (glavni prozor i slika u prozoru "Video") i tekstovi dijaloga.</summary>
public static class SaveFileText
{
    public const string NothingPlaying = "Nothing to save: no track";
    public const string NotDownloaded = "Nothing to save: the track is not downloaded yet";
    public const string FileMissing = "Nothing to save: the file is missing";
    public const string StillSaving = "Still saving the previous file…";
    public const string DialogTitle = "Save file";
    public const string AllFiles = "All files";

    private const string FilterSeparator = "|";
    private const string AllFilesPattern = "*.*";
    private const string ExtensionPatternPrefix = "*";

    private static readonly CompositeFormat SavingFormat = CompositeFormat.Parse("Saving: {0}…");
    private static readonly CompositeFormat SavedFormat = CompositeFormat.Parse("Saved: {0}");
    private static readonly CompositeFormat SavedToFoldersFormat = CompositeFormat.Parse("Saved to {0} folders: {1}");
    private static readonly CompositeFormat SavedToSomeFormat = CompositeFormat.Parse("Saved to {0} of {1} folders: {2}");
    private static readonly CompositeFormat AlreadySavedFormat = CompositeFormat.Parse("Already saved: {0}");
    private static readonly CompositeFormat FailedFormat = CompositeFormat.Parse("Could not save {0}");
    private static readonly CompositeFormat FilterFormat = CompositeFormat.Parse("{0} file");

    public static string FormatSaving(string fileName) => Format(SavingFormat, fileName);

    /// <summary>Natpis posle čuvanja na jedno ili više mesta.</summary>
    public static string FormatResult(string fileName, IReadOnlyList<SaveFileResult> results)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(results);

        var saved = results.Count(result => result.Outcome != SaveFileOutcome.Failed);
        if (saved == 0)
        {
            return Format(FailedFormat, fileName);
        }

        if (saved < results.Count)
        {
            return string.Format(CultureInfo.CurrentCulture, SavedToSomeFormat, saved, results.Count, fileName);
        }

        if (results.All(result => result.Outcome == SaveFileOutcome.AlreadyThere))
        {
            return Format(AlreadySavedFormat, fileName);
        }

        return results.Count == 1
            ? Format(SavedFormat, fileName)
            : string.Format(CultureInfo.CurrentCulture, SavedToFoldersFormat, results.Count, fileName);
    }

    /// <summary>Filter dijaloga: "MP4 file|*.mp4|All files|*.*" (bez nastavka samo "All files").</summary>
    public static string GetDialogFilter(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        var allFiles = AllFiles + FilterSeparator + AllFilesPattern;
        var extension = Path.GetExtension(fileName);
        if (extension.Length <= 1)
        {
            return allFiles;
        }

        var name = Format(FilterFormat, extension[1..].ToUpperInvariant());
        return name + FilterSeparator + ExtensionPatternPrefix + extension + FilterSeparator + allFiles;
    }

    private static string Format(CompositeFormat format, string value) => string.Format(CultureInfo.CurrentCulture, format, value);
}
