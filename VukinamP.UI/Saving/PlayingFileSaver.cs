using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;
using VukinamP.Playback.Player;

namespace VukinamP.UI.Saving;

/// <summary>
/// Ctrl+S ("Save file…"): kopija fajla koji svira. Po podešavanju "Ctrl+S saves the playing file" pita gde (dijalog
/// "Save as"; podrazumevano), ili kopira bez pitanja u sve foldere iz "Save to folders" (bez foldera ipak pita).
/// Kopiranje ide van UI niti, a ishod se javlja natpisom. Dok jedno čuvanje traje, novo se ne pokreće.
/// </summary>
public sealed partial class PlayingFileSaver
{
    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly SavableFileLocator _locator;
    private readonly Action<string> _showNotice;
    private readonly Func<IWin32Window?, SavableFile, string, string?> _chooseTarget;
    private readonly ILogger _logger;
    private string? _lastFolder;

    /// <param name="showNotice">Natpis za korisnika (glavni prozor, slika u prozoru "Video").</param>
    /// <param name="chooseTarget">
    /// Bira putanju kopije (vlasnik, fajl, početni folder; null je odustajanje); podrazumevano dijalog "Save as".
    /// </param>
    public PlayingFileSaver(
        IPlayer player,
        ISettings settings,
        SavableFileLocator locator,
        Action<string> showNotice,
        Func<IWin32Window?, SavableFile, string, string?>? chooseTarget = null,
        ILogger<PlayingFileSaver>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(showNotice);

        _player = player;
        _settings = settings;
        _locator = locator;
        _showNotice = showNotice;
        _chooseTarget = chooseTarget ?? ChooseWithDialog;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Da li kopiranje upravo traje.</summary>
    public bool IsSaving { get; private set; }

    /// <summary>Čuva fajl koji svira; <paramref name="owner"/> je vlasnik dijaloga (aktivan prozor, i na celom ekranu).</summary>
    public async Task SaveAsync(IWin32Window? owner)
    {
        if (IsSaving)
        {
            _showNotice(SaveFileText.StillSaving);
            return;
        }

        var track = _player.Snapshot.Track;
        if (_locator.Find(track) is not { } file)
        {
            _showNotice(track switch
            {
                null => SaveFileText.NothingPlaying,
                { Location: YouTubeLocation } => SaveFileText.NotDownloaded,
                _ => SaveFileText.FileMissing,
            });
            return;
        }

        var folders = _settings.GetValue(SaveFileModeSetting.Instance) == SaveFileMode.PresetFolders
            ? _settings.GetValue(SaveFoldersSetting.Instance)
            : FolderList.Empty;

        Func<IReadOnlyList<SaveFileResult>> copy;
        if (folders.Count > 0)
        {
            copy = () => [.. folders.Select(folder => FileSaveCopier.CopyToFolder(file.SourcePath, file.FileName, folder))];
        }
        else
        {
            var initialFolder = _lastFolder is not null && Directory.Exists(_lastFolder)
                ? _lastFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (_chooseTarget(owner, file, initialFolder) is not { } target)
            {
                return;
            }

            _lastFolder = Path.GetDirectoryName(target);
            copy = () => [FileSaveCopier.CopyTo(file.SourcePath, target)];
        }

        IsSaving = true;
        try
        {
            _showNotice(SaveFileText.FormatSaving(file.FileName));
            var results = await Task.Run(copy).ConfigureAwait(true);
            foreach (var result in results)
            {
                if (result.Outcome == SaveFileOutcome.Failed)
                {
                    LogSaveFailed(_logger, file.SourcePath, result.TargetPath, result.Error);
                }
                else
                {
                    LogSaved(_logger, file.SourcePath, result.TargetPath, result.Outcome);
                }
            }

            _showNotice(SaveFileText.FormatResult(file.FileName, results));
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static string? ChooseWithDialog(IWin32Window? owner, SavableFile file, string initialFolder)
    {
        using var dialog = new SaveFileDialog
        {
            Title = SaveFileText.DialogTitle,
            FileName = file.FileName,
            InitialDirectory = initialFolder,
            Filter = SaveFileText.GetDialogFilter(file.FileName),
            DefaultExt = Path.GetExtension(file.FileName).TrimStart('.'),
            AddExtension = true,
            OverwritePrompt = true,
        };

        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ctrl+S: {Source} -> {Target} ({Outcome}).")]
    private static partial void LogSaved(ILogger logger, string source, string target, SaveFileOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ctrl+S: {Source} ne može da se sačuva u {Target}.")]
    private static partial void LogSaveFailed(ILogger logger, string source, string target, Exception? exception);
}
