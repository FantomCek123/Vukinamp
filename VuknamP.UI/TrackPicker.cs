using VuknamP.Core.Importing;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.Sources.Folders;
using VuknamP.UI.PlaylistWindow;

namespace VuknamP.UI;

/// <summary>
/// Pesme za dodavanje: dijalog "Add" (jedno dugme za fajlove i foldere), dijalog "Add URL" (YouTube link) i prevučene
/// putanje i linkovi. Izabrani fajlovi se dodaju kao fajlovi, a izabran folder kao folder (pesme direktno u njemu,
/// bez podfoldera, poređane kao u Exploreru). Pesme pronalazi <see cref="ITrackImporter"/> (lanac uvoznika iz
/// composition root-a).
/// </summary>
internal static class TrackPicker
{
    private const string DialogTitle = "Select files, or open a folder and click Open to add the whole folder (no subfolders)";
    private const string ThisFolderPlaceholder = "This folder";
    private const string NoSupportedFilesText = "No supported audio files or links were found.";
    private const string AudioFilesFilterName = "Audio files";
    private const string AllFilesFilter = "All files|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string MessageCaption = "VuknamP";
    private const string UrlDialogTitle = "Add URL";
    private const string UrlDialogLabel = "YouTube video or playlist link:";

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
    /// Pita za link (link iz clipboard-a je unapred upisan); null ako je korisnik odustao ili nije upisao ništa.
    /// </summary>
    public static string? AskUrl(IWin32Window owner)
    {
        var initial = GetClipboardLink() ?? string.Empty;
        return TextPrompt.Ask(owner, UrlDialogTitle, UrlDialogLabel, initial);
    }

    /// <summary>
    /// Pesme iz prevučenih fajlova, foldera i linkova. Lokalne putanje idu po redosledu imena kao u Exploreru, a
    /// linkovi posle njih, kako su zadati. Poruka samo kad folder ne može da se pročita, kad YouTube link ne uspe ili
    /// kad nema pesama; nepodržani i nestali fajlovi se preskaču bez poruke.
    /// </summary>
    public static async Task<IReadOnlyList<Track>> ImportAsync(IWin32Window owner, ITrackImporter importer, IReadOnlyList<string> sources)
    {
        var localPaths = sources.Where(source => !string.IsNullOrWhiteSpace(source) && Path.IsPathFullyQualified(source)).ToList();
        var links = sources.Where(source => !string.IsNullOrWhiteSpace(source) && !Path.IsPathFullyQualified(source));
        var result = await importer.ImportAsync([.. NaturalFileNameComparer.Instance.OrderPaths(localPaths), .. links]);

        var message = ImportIssueText.Build(result.Issues);
        if (message is not null)
        {
            ShowWarning(owner, message);
        }
        else if (result.Tracks.Count == 0)
        {
            ShowWarning(owner, NoSupportedFilesText);
        }

        return result.Tracks;
    }

    private static string? GetClipboardLink()
    {
        try
        {
            var links = Clipboard.ContainsText() ? DroppedFiles.GetLinks(Clipboard.GetText()) : [];
            return links.Count > 0 ? links[0] : null;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Clipboard je zauzet drugim programom; polje ostaje prazno.
            return null;
        }
    }

    private static string BuildFileFilter()
    {
        var patterns = string.Join(FilterPatternSeparator, AudioFileTypes.Extensions.Select(extension => ExtensionWildcard + extension));
        return AudioFilesFilterName + FilterSeparator + patterns + FilterSeparator + AllFilesFilter;
    }

    private static void ShowWarning(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, MessageCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
