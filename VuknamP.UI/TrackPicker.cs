using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.Sources.Folders;

namespace VuknamP.UI;

/// <summary>
/// Dijalog "Dodaj…": jedno dugme za fajlove i foldere. Izabrani fajlovi se dodaju kao fajlovi, a izabran folder kao
/// folder (pesme direktno u njemu, bez podfoldera, poređane kao u Windows Exploreru).
/// </summary>
internal static class TrackPicker
{
    private const string DialogTitle = "Izaberi pesme, ili uđi u folder i klikni Otvori (dodaju se pesme iz foldera, bez podfoldera)";
    private const string ThisFolderPlaceholder = "Ovaj folder";
    private const string NoSupportedFilesText = "U izabranom folderu nema podržanih audio fajlova.";
    private const string FolderErrorText = "Folder ne može da se pročita: ";
    private const string AudioFilesFilterName = "Audio fajlovi";
    private const string AllFilesFilter = "Svi fajlovi|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string MessageCaption = "VuknamP";

    private static readonly Comparer<string> FileNameOrder = Comparer<string>.Create(NaturalFileNameComparer.Instance.CompareFileNames);

    /// <summary>
    /// Pita korisnika za fajlove ili folder i vraća pesme; prazno ako je odustao ili u folderu nema pesama (tada
    /// prikazuje poruku). Windows dijalog ne bira fajlove i foldere zajedno, pa polje za ime unapred sadrži
    /// "Ovaj folder": izabrani fajlovi ga zamene, a ako korisnik samo uđe u folder i klikne Otvori, dijalog vrati to
    /// nepostojeće ime u tom folderu i dodaje se ceo folder.
    /// </summary>
    public static async Task<IReadOnlyList<Track>> PickAsync(IWin32Window owner)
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

        var files = new List<string>();
        string? folder = null;
        foreach (var path in selected)
        {
            if (File.Exists(path))
            {
                files.Add(path);
            }
            else if (Directory.Exists(path))
            {
                folder ??= path;
            }
            else if (Path.GetDirectoryName(path) is { } parent && Directory.Exists(parent))
            {
                folder ??= parent;
            }
        }

        if (files.Count > 0)
        {
            files.Sort(FileNameOrder);
            return [.. files.Select(path => new Track(LocalFileLocation.FromPath(path)))];
        }

        return folder is null ? [] : await ImportFolderAsync(owner, folder);
    }

    private static async Task<IReadOnlyList<Track>> ImportFolderAsync(IWin32Window owner, string folder)
    {
        IReadOnlyList<Track> tracks;
        try
        {
            tracks = await FolderTrackImporter.ImportAsync(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowWarning(owner, FolderErrorText + exception.Message);
            return [];
        }

        if (tracks.Count == 0)
        {
            ShowWarning(owner, NoSupportedFilesText);
        }

        return tracks;
    }

    private static string BuildFileFilter()
    {
        var patterns = string.Join(FilterPatternSeparator, AudioFileTypes.Extensions.Select(extension => ExtensionWildcard + extension));
        return AudioFilesFilterName + FilterSeparator + patterns + FilterSeparator + AllFilesFilter;
    }

    private static void ShowWarning(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, MessageCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
