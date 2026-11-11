using System.Globalization;
using System.Text;
using VuknamP.Audio.Decoding;
using VuknamP.Audio.Engine;
using VuknamP.Core.Media;

namespace VuknamP.UI;

/// <summary>
/// Privremeni glavni prozor za ručnu proveru zvuka (koraci 11–13): otvori fajl, Play/Pause/Stop, seek, glasnoća,
/// balans i stanje izlaza. Izuzetno zove audio engine direktno; od koraka 14 UI razgovara samo sa <c>IPlayer</c>-om,
/// a pravi izgled dolazi u koraku 17.
/// </summary>
internal sealed class MainForm : Form
{
    private const string WindowTitle = "VuknamP";
    private const string TitleSeparator = " - ";
    private const string OpenButtonText = "Otvori…";
    private const string PlayButtonText = "Play";
    private const string PauseButtonText = "Pause";
    private const string StopButtonText = "Stop";
    private const string VolumeLabelText = "Glasnoća";
    private const string BalanceLabelText = "Balans";
    private const string NoFileText = "Nijedan fajl nije otvoren.";
    private const string OpeningText = "Otvaram…";
    private const string AudioFilesFilterName = "Audio fajlovi";
    private const string AllFilesFilter = "Svi fajlovi|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string ErrorCaption = "Greška";
    private const string CannotPlayText = "Pesma ne može da se pusti: ";
    private const string EndedWithErrorText = "Pesma je prekinuta zbog greške: ";
    private const string TimeFormat = @"mm\:ss";
    private const string LongTimeFormat = @"h\:mm\:ss";
    private const string TimeSeparator = " / ";
    private const int StatusRefreshMilliseconds = 100;
    private const int Spacing = 8;
    private const int PositionSteps = 1_000;
    private const int VolumeSteps = 100;
    private const int BalanceSteps = 100;
    private const int SliderWidth = 160;

    private static readonly Size ClientAreaSize = new(460, 230);
    private static readonly Size ButtonSize = new(80, 28);
    private static readonly CompositeFormat StatusFormat =
        CompositeFormat.Parse("Stanje: {0}   Izlaz: {1}   Underrun: {2}   Oporavak izlaza: {3}");

    private readonly AudioEngine _engine = new();
    private readonly Button _openButton;
    private readonly Button _playButton;
    private readonly Button _pauseButton;
    private readonly Button _stopButton;
    private readonly Label _fileLabel;
    private readonly Label _timeLabel;
    private readonly Label _statusLabel;
    private readonly TrackBar _positionBar;
    private readonly TrackBar _volumeBar;
    private readonly TrackBar _balanceBar;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private string? _filePath;
    private bool _isOpening;
    private bool _isDraggingPosition;

    public MainForm()
    {
        Text = WindowTitle;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = ClientAreaSize;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Spacing / 2) };
        _openButton = CreateButton(OpenButtonText, OnOpenClick);
        _playButton = CreateButton(PlayButtonText, OnPlayClick);
        _pauseButton = CreateButton(PauseButtonText, (_, _) => _engine.Pause());
        _stopButton = CreateButton(StopButtonText, (_, _) => _engine.Stop());
        buttons.Controls.AddRange([_openButton, _playButton, _pauseButton, _stopButton]);

        _fileLabel = CreateLabel();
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
        _volumeBar.Scroll += (_, _) => _engine.Volume = (float)_volumeBar.Value / VolumeSteps;

        _balanceBar = new TrackBar { Minimum = -BalanceSteps, Maximum = BalanceSteps, TickStyle = TickStyle.None, Width = SliderWidth };
        _balanceBar.Scroll += (_, _) => _engine.Balance = (float)_balanceBar.Value / BalanceSteps;

        var sliders = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Spacing / 2) };
        sliders.Controls.AddRange(
        [
            new Label { Text = VolumeLabelText, AutoSize = true, Anchor = AnchorStyles.Left },
            _volumeBar,
            new Label { Text = BalanceLabelText, AutoSize = true, Anchor = AnchorStyles.Left },
            _balanceBar,
        ]);

        // Dock.Top slaže odozdo nagore po redosledu dodavanja.
        Controls.AddRange([_statusLabel, sliders, _positionBar, _timeLabel, _fileLabel, buttons]);

        _statusTimer = new System.Windows.Forms.Timer { Interval = StatusRefreshMilliseconds };
        _statusTimer.Tick += (_, _) => UpdateView();
        _statusTimer.Start();

        _engine.TrackEnded += (_, e) => RunOnUiThread(() => OnTrackEnded(e));

        UpdateView();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
            _engine.Dispose();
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
        var button = new Button { Text = text, Size = ButtonSize };
        button.Click += onClick;
        return button;
    }

    private static Label CreateLabel() =>
        new() { Dock = DockStyle.Top, AutoEllipsis = true, Padding = new Padding(Spacing, 0, Spacing, 0) };

    private async void OnOpenClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = BuildFileFilter() };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            await OpenAndPlayAsync(dialog.FileName);
        }
    }

    private async void OnPlayClick(object? sender, EventArgs e)
    {
        if (_engine.State == AudioEngineState.Paused)
        {
            _engine.Resume();
        }
        else if (_engine.State == AudioEngineState.Stopped && _filePath is not null)
        {
            await OpenAndPlayAsync(_filePath);
        }
    }

    private async Task OpenAndPlayAsync(string path)
    {
        _isOpening = true;
        UpdateView();

        try
        {
            var track = await _engine.PrepareAsync(() => AudioFileOpener.Open(path));
            if (track.Error is not null && track.DecodedDuration == TimeSpan.Zero)
            {
                track.Dispose();
                ShowError(CannotPlayText + track.Error.Message);
                return;
            }

            _filePath = path;
            _engine.Play(track);
        }
        catch (AudioFileOpenException exception)
        {
            ShowError(CannotPlayText + exception.Message);
        }
        finally
        {
            _isOpening = false;
            UpdateView();
        }
    }

    // Seek tek kad korisnik pusti miš ili taster: vučenje ne otvara fajl za svaki pomeraj.
    private async void OnPositionReleased(object? sender, EventArgs e)
    {
        _isDraggingPosition = false;
        await SeekToBarAsync();
    }

    private async Task SeekToBarAsync()
    {
        if (_engine.CurrentTrack is not { } track)
        {
            return;
        }

        var target = track.Duration * ((double)_positionBar.Value / PositionSteps);
        try
        {
            await _engine.SeekAsync(target);
        }
        catch (AudioFileOpenException exception)
        {
            ShowError(CannotPlayText + exception.Message);
        }
    }

    private void OnTrackEnded(TrackEndedEventArgs e)
    {
        if (e.Error is not null)
        {
            ShowError(EndedWithErrorText + e.Error.Message);
        }

        UpdateView();
    }

    private void UpdateView()
    {
        var state = _engine.State;
        var track = _engine.CurrentTrack;

        _openButton.Enabled = !_isOpening;
        _playButton.Enabled = !_isOpening && (state == AudioEngineState.Paused || (state == AudioEngineState.Stopped && _filePath is not null));
        _pauseButton.Enabled = !_isOpening && state == AudioEngineState.Playing;
        _stopButton.Enabled = !_isOpening && state != AudioEngineState.Stopped;
        _positionBar.Enabled = track is not null;

        _fileLabel.Text = _isOpening ? OpeningText : _filePath ?? NoFileText;
        Text = _filePath is null ? WindowTitle : Path.GetFileName(_filePath) + TitleSeparator + WindowTitle;

        var position = track?.Position ?? TimeSpan.Zero;
        var duration = track?.Duration ?? TimeSpan.Zero;
        _timeLabel.Text = FormatTime(position) + TimeSeparator + FormatTime(duration);

        if (!_isDraggingPosition)
        {
            _positionBar.Value = duration > TimeSpan.Zero
                ? (int)Math.Clamp(position / duration * PositionSteps, 0, PositionSteps)
                : 0;
        }

        _statusLabel.Text = string.Format(
            CultureInfo.InvariantCulture,
            StatusFormat,
            state,
            _engine.OutputState,
            _engine.UnderrunCount,
            _engine.OutputRecoveryCount);
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, ErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);

    private void RunOnUiThread(Action action)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(action);
        }
        else
        {
            action();
        }
    }
}
