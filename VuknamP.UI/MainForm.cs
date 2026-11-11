using System.Globalization;
using VuknamP.Audio.Decoding;
using VuknamP.Audio.Output;
using VuknamP.Audio.Simple;
using VuknamP.Core.Media;

namespace VuknamP.UI;

/// <summary>
/// Privremeni glavni prozor za ručnu proveru formata (korak 11): otvori fajl, Play/Pause/Stop, vreme.
/// Izuzetno zove audio direktno; od koraka 14 UI razgovara samo sa <c>IPlayer</c>-om, a pravi izgled dolazi u koraku 17.
/// </summary>
internal sealed class MainForm : Form
{
    private const string WindowTitle = "VuknamP";
    private const string TitleSeparator = " - ";
    private const string OpenButtonText = "Otvori…";
    private const string PlayButtonText = "Play";
    private const string PauseButtonText = "Pause";
    private const string StopButtonText = "Stop";
    private const string NoFileText = "Nijedan fajl nije otvoren.";
    private const string OpeningText = "Otvaram…";
    private const string AudioFilesFilterName = "Audio fajlovi";
    private const string AllFilesFilter = "Svi fajlovi|*.*";
    private const string ExtensionWildcard = "*";
    private const string FilterPatternSeparator = ";";
    private const string FilterSeparator = "|";
    private const string ErrorCaption = "Greška";
    private const string EndedWithErrorText = "Reprodukcija je prekinuta: ";
    private const string TimeFormat = @"mm\:ss";
    private const string LongTimeFormat = @"h\:mm\:ss";
    private const string TimeSeparator = " / ";
    private const int StatusRefreshMilliseconds = 250;
    private const int Spacing = 8;

    private static readonly Size ClientAreaSize = new(420, 110);
    private static readonly Size ButtonSize = new(80, 28);

    private readonly SingleFilePlayer _player = new();
    private readonly Button _openButton;
    private readonly Button _playButton;
    private readonly Button _pauseButton;
    private readonly Button _stopButton;
    private readonly Label _fileLabel;
    private readonly Label _timeLabel;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private bool _isOpening;

    public MainForm()
    {
        Text = WindowTitle;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = ClientAreaSize;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(Spacing / 2),
        };

        _openButton = CreateButton(OpenButtonText, OnOpenClick);
        _playButton = CreateButton(PlayButtonText, (_, _) => _player.Play());
        _pauseButton = CreateButton(PauseButtonText, (_, _) => _player.Pause());
        _stopButton = CreateButton(StopButtonText, (_, _) => _player.Stop());
        buttons.Controls.AddRange([_openButton, _playButton, _pauseButton, _stopButton]);

        _fileLabel = new Label { Dock = DockStyle.Top, AutoEllipsis = true, Padding = new Padding(Spacing, 0, Spacing, 0) };
        _timeLabel = new Label { Dock = DockStyle.Top, Padding = new Padding(Spacing, 0, Spacing, 0) };

        // Dock.Top slaže odozdo nagore po redosledu dodavanja.
        Controls.AddRange([_timeLabel, _fileLabel, buttons]);

        _statusTimer = new System.Windows.Forms.Timer { Interval = StatusRefreshMilliseconds };
        _statusTimer.Tick += (_, _) => UpdateTime();
        _statusTimer.Start();

        _player.StateChanged += (_, _) => RunOnUiThread(UpdateView);
        _player.PlaybackEnded += (_, e) => RunOnUiThread(() => ShowPlaybackError(e.Error));

        UpdateView();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
            _player.Dispose();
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

    private async void OnOpenClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = BuildFileFilter() };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _isOpening = true;
        UpdateView();

        try
        {
            await _player.OpenAsync(dialog.FileName);
            _player.Play();
        }
        catch (AudioFileOpenException exception)
        {
            ShowError(exception.Message);
        }
        catch (AudioOutputException exception)
        {
            ShowError(exception.Message + Environment.NewLine + exception.InnerException?.Message);
        }
        finally
        {
            _isOpening = false;
            UpdateView();
        }
    }

    private void UpdateView()
    {
        var state = _player.State;
        var path = _player.FilePath;

        _openButton.Enabled = !_isOpening;
        _playButton.Enabled = !_isOpening && state is SingleFilePlayerState.Stopped or SingleFilePlayerState.Paused;
        _pauseButton.Enabled = !_isOpening && state == SingleFilePlayerState.Playing;
        _stopButton.Enabled = !_isOpening && state is SingleFilePlayerState.Playing or SingleFilePlayerState.Paused;

        _fileLabel.Text = _isOpening ? OpeningText : path ?? NoFileText;
        Text = path is null ? WindowTitle : Path.GetFileName(path) + TitleSeparator + WindowTitle;
        UpdateTime();
    }

    private void UpdateTime() =>
        _timeLabel.Text = FormatTime(_player.Position) + TimeSeparator + FormatTime(_player.Duration);

    private void ShowPlaybackError(Exception? error)
    {
        if (error is not null)
        {
            ShowError(EndedWithErrorText + error.Message);
        }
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
