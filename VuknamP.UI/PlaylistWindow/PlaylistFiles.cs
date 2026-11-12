using System.Globalization;
using System.Text;
using VuknamP.Core.Playlists;
using VuknamP.Infrastructure.Playlists.M3u;
using VuknamP.Playback.Playlists;

namespace VuknamP.UI.PlaylistWindow;

/// <summary>
/// Učitavanje i čuvanje plejlisti u M3U fajlove preko dijaloga. Učitani fajl postaje nova plejlista u programu (kopija:
/// program ne menja korisnikov fajl, već pesme plejlisti između pokretanja čuva u svom folderu, <c>IAppPaths.PlaylistsDirectory</c>).
/// </summary>
internal sealed class PlaylistFiles
{
    private const string MessageCaption = "VuknamP";
    private const string OpenTitle = "Load playlist";
    private const string SaveTitle = "Save playlist";
    private const string FileFilter = "M3U playlists|*.m3u;*.m3u8|All files|*.*";
    private const string DefaultExtension = "m3u8";
    private const string InvalidFileNameChars = "\\/:*?\"<>|";
    private const char ReplacementChar = '_';

    private static readonly CompositeFormat ReadErrorFormat = CompositeFormat.Parse("The playlist '{0}' cannot be read: {1}");
    private static readonly CompositeFormat WriteErrorFormat = CompositeFormat.Parse("The playlist cannot be saved: {0}");
    private static readonly CompositeFormat SkippedFormat =
        CompositeFormat.Parse("Playlist '{0}': {1} lines were not recognized and were skipped.");

    private readonly M3uReader _reader = new(M3uLocationCodecs.CreateDefault());
    private readonly M3uWriter _writer = new(M3uLocationCodecs.CreateDefault());

    /// <summary>Pita za jedan ili više M3U fajlova i vraća plejliste (nove Id-jeve); prazno ako je korisnik odustao.</summary>
    public async Task<IReadOnlyList<Playlist>> OpenAsync(IWin32Window owner)
    {
        string[] paths;
        using (var dialog = new OpenFileDialog { Title = OpenTitle, Filter = FileFilter, Multiselect = true })
        {
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return [];
            }

            paths = dialog.FileNames;
        }

        var playlists = new List<Playlist>();
        foreach (var path in paths)
        {
            try
            {
                var result = await _reader.ReadFileAsync(path);
                playlists.Add(new Playlist(PlaylistId.New(), result.Name, result.Tracks));

                if (result.SkippedEntries.Count > 0)
                {
                    ShowWarning(owner, string.Format(CultureInfo.CurrentCulture, SkippedFormat, result.Name, result.SkippedEntries.Count));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                ShowWarning(owner, string.Format(CultureInfo.CurrentCulture, ReadErrorFormat, Path.GetFileName(path), exception.Message));
            }
        }

        return playlists;
    }

    /// <summary>Pita za mesto i upisuje plejlistu; vraća da li je sačuvana.</summary>
    public async Task<bool> SaveAsync(IWin32Window owner, Playlist playlist)
    {
        ArgumentNullException.ThrowIfNull(playlist);

        string path;
        using (var dialog = new SaveFileDialog
        {
            Title = SaveTitle,
            Filter = FileFilter,
            DefaultExt = DefaultExtension,
            AddExtension = true,
            FileName = ToFileName(playlist.Name),
        })
        {
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                return false;
            }

            path = dialog.FileName;
        }

        try
        {
            await _writer.WriteFileAsync(path, playlist);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowWarning(owner, string.Format(CultureInfo.CurrentCulture, WriteErrorFormat, exception.Message));
            return false;
        }
    }

    /// <summary>Ime plejliste kao ime fajla: znaci koje Windows ne dozvoljava se menjaju.</summary>
    public static string ToFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var text = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            text.Append(InvalidFileNameChars.Contains(character, StringComparison.Ordinal) || char.IsControl(character) ? ReplacementChar : character);
        }

        return text.ToString();
    }

    private static void ShowWarning(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, MessageCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
