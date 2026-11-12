using VuknamP.Core.Importing;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.Sources.Folders;

namespace VuknamP.UI;

/// <summary>
/// Pesme za dodavanje: dijalog "Add" (jedno dugme za fajlove i foldere) i prevučene putanje. Izabrani fajlovi se
/// dodaju kao fajlovi, a izabran folder kao folder (pesme direktno u njemu, bez podfoldera, poređane kao u Exploreru).
/// Pesme pronalazi <see cref="ITrackImporter"/> (lanac uvoznika iz composition root-a).
/// </summary>
internal static class TrackPicker
{
    private const string DialogTitle = "Select files, or open a folder and click Open to add the whole folder (no subfolders)";
    private const string ThisFolderPlaceholder = "This folder";
    private const string NoSupportedFilesText = "No supported audio files were found.";
    private const string FolderErrorText = "This folder cannot be read: ";
    private const string AudioFilesFilterName = "Audio files";
    private const string AllFilesFilter = "All files|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string MessageCaption = "VuknamP";

    /// <summary>
    /// Pita korisnika za fajlove ili folder i vraća pesme; prazno ako je odustao ili nema pesama (tada prikazuje
    /// poruku). Windows dijalog ne bira fajlove i foldere zajedno, pa polje za ime unapred sadrži "This folder":
    /// izabrani fajlovi ga zamene, a ako korisnik samo uđe u folder i klikne Open, dijalog vrati to nepostojeće ime u
    /// tom folderu i dodaje se ceo folder.
    /// </summary>
    public static async Task<IReadOnlyList<Track>> PickAsync(IWin32Window owner, ITrackImporter importer)
    {
        string[] selected;
        using (var dialog = new OpenFileDialog
        {
            Title = DialogTitle,
            Filter = BuildFileFilter(),
            Multiselect = true,
            CheckFileExists = false,
            ValidateNames = false,
            AddExtension = false,
            FileName = ThisFolderPlaceholder,
        })
        {
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return [];
            }

            selected = dialog.FileNames;
        }

        var files = selected.Where(File.Exists).ToList();
        if (files.Count > 0)
        {
            return await ImportAsync(owner, importer, files);
        }

        var folder = selected
            .Select(path => Directory.Exists(path) ? path : Path.GetDirectoryName(path))
            .FirstOrDefault(path => path is not null && Directory.Exists(path));

        return folder is null ? [] : await ImportAsync(owner, importer, [folder]);
    }

    /// <summary>
    /// Pesme iz prevučenih fajlova i foldera, po redosledu imena kao u Exploreru. Poruka samo kad folder ne može da se
    /// pročita ili nema pesama; nepodržani i nestali fajlovi se preskaču bez poruke.
    /// </summary>
    public static async Task<IReadOnlyList<Track>> ImportAsync(IWin32Window owner, ITrackImporter importer, IReadOnlyList<string> paths)
    {
        var result = await importer.ImportAsync(NaturalFileNameComparer.Instance.OrderPaths(paths));

        var unreadable = result.Issues
            .Where(issue => issue.Problem == TrackImportProblem.Unreadable)
            .Select(issue => issue.Source)
            .ToList();

        if (unreadable.Count > 0)
        {
            ShowWarning(owner, FolderErrorText + string.Join(Environment.NewLine, unreadable));
        }
        else if (result.Tracks.Count == 0)
        {
            ShowWarning(owner, NoSupportedFilesText);
        }

        return result.Tracks;
    }

    private static string BuildFileFilter()
    {
        var patterns = string.Join(FilterPatternSeparator, AudioFileTypes.Extensions.Select(extension => ExtensionWildcard + extension));
        return AudioFilesFilterName + FilterSeparator + patterns + FilterSeparator + AllFilesFilter;
    }

    private static void ShowWarning(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, MessageCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
