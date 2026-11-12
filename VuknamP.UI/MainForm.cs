using System.Globalization;
using System.Text;
using VuknamP.Core.Media;
using VuknamP.Core.Tracks;
using VuknamP.Playback.Player;
using VuknamP.Sources.Folders;

namespace VuknamP.UI;

/// <summary>
/// Privremeni glavni prozor za ručnu proveru plejera: dodavanje fajlova ili foldera na listu (bez prekida onoga što
/// svira), brisanje svega, Prev/Play/Pause/Stop/Next, Shuffle i Repeat, seek, glasnoća i balans.
/// Razgovara samo sa <see cref="IPlayer"/>-om; pravi izgled dolazi u koraku 17.
/// </summary>
internal sealed class MainForm : Form
{
    private const string WindowTitle = "VuknamP";
    private const string TitleSeparator = " - ";
    private const string AddButtonText = "Dodaj…";
    private const string ClearButtonText = "Obriši sve";
    private const string AddDialogTitle = "Izaberi pesme, ili uđi u folder i klikni Otvori (dodaju se pesme iz foldera, bez podfoldera)";
    private const string ThisFolderPlaceholder = "Ovaj folder";
    private const string NoSupportedFilesText = "U izabranom folderu nema podržanih audio fajlova.";
    private const string FolderErrorText = "Folder ne može da se pročita: ";
    private const string PreviousButtonText = "Prev";
    private const string PlayButtonText = "Play";
    private const string PauseButtonText = "Pause";
    private const string StopButtonText = "Stop";
    private const string NextButtonText = "Next";
    private const string ShuffleText = "Shuffle";
    private const string RepeatText = "Repeat";
    private const string VolumeLabelText = "Glasnoća";
    private const string BalanceLabelText = "Balans";
    private const string AudioFilesFilterName = "Audio fajlovi";
    private const string AllFilesFilter = "Svi fajlovi|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string MessageCaption = "VuknamP";
    private const string TimeFormat = @"mm\:ss";
    private const string LongTimeFormat = @"h\:mm\:ss";
    private const string TimeSeparator = " / ";
    private const int StatusRefreshMilliseconds = 100;
    private const int Spacing = 8;
    private const int PositionSteps = 1_000;
    private const int VolumeSteps = 100;
    private const int BalanceSteps = 100;
    private const int SliderWidth = 160;

    private static readonly Size ClientAreaSize = new(640, 250);
    private static readonly Size ButtonMinimumSize = new(60, 28);
    private static readonly Comparer<string> FileNameOrder = Comparer<string>.Create(NaturalFileNameComparer.Instance.CompareFileNames);
    private static readonly CompositeFormat StatusFormat =
        CompositeFormat.Parse("Stanje: {0}   U redu: {1}   Pesama na listi: {2}");
    private static readonly CompositeFormat FailuresFormat =
        CompositeFormat.Parse("Plejer je pauziran: {0} pesama zaredom nije moglo da se pusti. Proveri fajlove, pa pritisni Play.");

    private readonly IPlayer _player;
    private readonly Label _trackLabel;
    private readonly Label _timeLabel;
    private readonly Label _statusLabel;
    private readonly TrackBar _positionBar;
    private readonly TrackBar _volumeBar;
    private readonly TrackBar _balanceBar;
    private readonly CheckBox _shuffleBox;
    private readonly CheckBox _repeatBox;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private bool _isDraggingPosition;
    private bool _isUpdatingView;

    public MainForm(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        _player = player;

        Text = WindowTitle;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = ClientAreaSize;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Spacing / 2) };
        buttons.Controls.AddRange(
        [
            CreateButton(AddButtonText, OnAddClick),
            CreateButton(ClearButtonText, (_, _) => _player.ClearAll()),
            CreateButton(PreviousButtonText, (_, _) => _player.Previous()),
            CreateButton(PlayButtonText, (_, _) => _player.Play()),
            CreateButton(PauseButtonText, (_, _) => _player.Pause()),
            CreateButton(StopButtonText, (_, _) => _player.Stop()),
            CreateButton(NextButtonText, (_, _) => _player.Next()),
        ]);

        _trackLabel = CreateLabel();
        _timeLabel = CreateLabel();
        _statusLabel = CreateLabel();

        _positionBar = new TrackBar
        {
            Dock = DockStyle.Top,
            Maximum = PositionSteps,
            TickStyle = TickStyle.None,
            SmallChange = PositionSteps / 100,
            LargeChange = PositionSteps / 10,
        };
        _positionBar.MouseDown += (_, _) => _isDraggingPosition = true;
        _positionBar.MouseUp += OnPositionReleased;
        _positionBar.KeyDown += (_, _) => _isDraggingPosition = true;
        _positionBar.KeyUp += OnPositionReleased;

        _volumeBar = new TrackBar { Maximum = VolumeSteps, Value = VolumeSteps, TickStyle = TickStyle.None, Width = SliderWidth };
        _volumeBar.Scroll += (_, _) => _player.SetVolume((float)_volumeBar.Value / VolumeSteps);

        _balanceBar = new TrackBar { Minimum = -BalanceSteps, Maximum = BalanceSteps, TickStyle = TickStyle.None, Width = SliderWidth };
        _balanceBar.Scroll += (_, _) => _player.SetBalance((float)_balanceBar.Value / BalanceSteps);

        _shuffleBox = new CheckBox { Text = ShuffleText, AutoSize = true };
        _shuffleBox.CheckedChanged += (_, _) => OnModeChanged(() => _player.SetShuffle(_shuffleBox.Checked));
        _repeatBox = new CheckBox { Text = RepeatText, AutoSize = true };
        _repeatBox.CheckedChanged += (_, _) => OnModeChanged(() => _player.SetRepeat(_repeatBox.Checked));

        var controls = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Spacing / 2) };
        controls.Controls.AddRange(
        [
            _shuffleBox,
            _repeatBox,
            new Label { Text = VolumeLabelText, AutoSize = true, Anchor = AnchorStyles.Left },
            _volumeBar,
            new Label { Text = BalanceLabelText, AutoSize = true, Anchor = AnchorStyles.Left },
            _balanceBar,
        ]);

        // Dock.Top slaže odozdo nagore po redosledu dodavanja.
        Controls.AddRange([_statusLabel, controls, _positionBar, _timeLabel, _trackLabel, buttons]);

        _statusTimer = new System.Windows.Forms.Timer { Interval = StatusRefreshMilliseconds };
        _statusTimer.Tick += (_, _) => UpdateView();
        _statusTimer.Start();

        _player.StateChanged += (_, _) => UpdateView();
        _player.PausedAfterFailures += (_, e) => ShowMessage(string.Format(CultureInfo.CurrentCulture, FailuresFormat, e.FailureCount));

        UpdateView();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    private static string BuildFileFilter()
    {
        var patterns = string.Join(FilterPatternSeparator, AudioFileTypes.Extensions.Select(extension => ExtensionWildcard + extension));
        return AudioFilesFilterName + FilterSeparator + patterns + FilterSeparator + AllFilesFilter;
    }

    private static string FormatTime(TimeSpan time) =>
        time.ToString(time.TotalHours >= 1 ? LongTimeFormat : TimeFormat, CultureInfo.InvariantCulture);

    private static Button CreateButton(string text, EventHandler onClick)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = ButtonMinimumSize };
        button.Click += onClick;
        return button;
    }

    private static Label CreateLabel() =>
        new() { Dock = DockStyle.Top, AutoEllipsis = true, Padding = new Padding(Spacing, 0, Spacing, 0) };

    /// <summary>
    /// Jedno dugme za fajlove i foldere. Windows dijalog ne bira fajlove i foldere zajedno, pa polje za ime unapred
    /// sadrži "Ovaj folder": izabrani fajlovi ga zamene, a ako korisnik samo uđe u folder i klikne Otvori,
    /// dijalog vrati to nepostojeće ime u tom folderu i dodaje se ceo folder.
    /// </summary>
    private async void OnAddClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = AddDialogTitle,
            Filter = BuildFileFilter(),
            Multiselect = true,
            CheckFileExists = false,
            ValidateNames = false,
            AddExtension = false,
            FileName = ThisFolderPlaceholder,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var files = new List<string>();
        string? folder = null;
        foreach (var path in dialog.FileNames)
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
            AddTracks([.. files.Select(path => new Track(LocalFileLocation.FromPath(path)))]);
        }
        else if (folder is not null)
        {
            await AddFolderAsync(folder);
        }
    }

    private async Task AddFolderAsync(string folder)
    {
        IReadOnlyList<Track> tracks;
        try
        {
            tracks = await FolderTrackImporter.ImportAsync(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowMessage(FolderErrorText + exception.Message);
            return;
        }

        if (tracks.Count == 0)
        {
            ShowMessage(NoSupportedFilesText);
            return;
        }

        AddTracks(tracks);
    }

    // Sve pesme idu na jednu listu (plejlista je grupa pesama za tranziciju; više njih dolazi sa prozorom plejliste).
    // Dodavanje ne prekida ono što svira; ako ništa ne svira, puštanje kreće (uz Shuffle od nasumične pesme).
    private void AddTracks(IReadOnlyList<Track> tracks)
    {
        var snapshot = _player.Snapshot;
        if (snapshot.Playlists.IsEmpty)
        {
            return;
        }

        _player.AddTracks(snapshot.Playlists[0].Id, tracks);
        if (snapshot.Status == PlayerStatus.Stopped)
        {
            _player.Play();
        }
    }

    // Seek tek kad korisnik pusti miš ili taster: vučenje ne otvara fajl za svaki pomeraj.
    private void OnPositionReleased(object? sender, EventArgs e)
    {
        _isDraggingPosition = false;

        var snapshot = _player.Snapshot;
        if (snapshot.CanSeek && snapshot.Duration is { } duration)
        {
            _player.Seek(duration * ((double)_positionBar.Value / PositionSteps));
        }
    }

    private void OnModeChanged(Action apply)
    {
        if (!_isUpdatingView)
        {
            apply();
        }
    }

    private void UpdateView()
    {
        if (IsDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;
        _isUpdatingView = true;

        try
        {
            // Bez pesme (npr. posle "Obriši sve") ne piše ništa.
            var track = snapshot.Track;
            _trackLabel.Text = track?.DisplayTitle ?? string.Empty;
            Text = track is null ? WindowTitle : track.DisplayTitle + TitleSeparator + WindowTitle;

            var duration = snapshot.Duration ?? TimeSpan.Zero;
            _timeLabel.Text = track is null ? string.Empty : FormatTime(snapshot.Position) + TimeSeparator + FormatTime(duration);

            _positionBar.Enabled = snapshot.CanSeek;
            if (!_isDraggingPosition)
            {
                _positionBar.Value = duration > TimeSpan.Zero
                    ? (int)Math.Clamp(snapshot.Position / duration * PositionSteps, 0, PositionSteps)
                    : 0;
            }

            _shuffleBox.Checked = snapshot.Modes.Shuffle;
            _repeatBox.Checked = snapshot.Modes.Repeat;

            _statusLabel.Text = string.Format(
                CultureInfo.InvariantCulture,
                StatusFormat,
                snapshot.Status,
                snapshot.Queue.Count,
                snapshot.Playlists.Playlists.Sum(playlist => playlist.Count));
        }
        finally
        {
            _isUpdatingView = false;
        }
    }

    private void ShowMessage(string message) =>
        MessageBox.Show(this, message, MessageCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
