using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Settings;
using VukinamP.Playback.Transitions;
using VukinamP.UI.Preferences;
using VukinamP.UI.Windows;

namespace VukinamP.UI.TransitionWindow;

/// <summary>
/// Prozor "Transition properties": trenutne težine plejlisti i stanje sata, grafikon težina u vremenu sa oznakom
/// trenutnog vremena, klizač za postavljanje vremena, dugmad Reset, Pause/Resume i Next playlist, i podešavanja
/// tranzicije (ista kao u Preferences, grupa "Transition").
/// </summary>
/// <remarks>
/// <para>
/// Upravljanje ide samo kroz <see cref="IPlayer"/>, a podešavanja kroz <see cref="ISettings"/>: promena ovde važi
/// odmah (bez OK), a vidi se i u dijalogu Preferences, i obrnuto. Podešavanja se grade iz kataloga, pa se novo
/// podešavanje tranzicije pojavi samo.
/// </para>
/// <para>
/// Prozor nije modalan i postoji jedan; zatvaranje ga samo sakriva. Dok je otvoren, osvežava se četiri puta u sekundi
/// i na svaku promenu stanja plejera; grafikon se crta ponovo samo kad se nešto vidljivo promeni.
/// </para>
/// </remarks>
public sealed class TransitionForm : Form
{
    private const string Title = "Transition properties";
    private const string ResetButtonText = "Reset";
    private const string PauseText = "Pause";
    private const string ResumeText = "Resume";
    private const string NextPlaylistText = "Next playlist";
    private const string CloseText = "Close";
    private const string SettingsText = "Settings";
    private const string NowPrefix = "Now: ";
    private const string NameSuffix = ":";
    private const string ResetToolTip = "Starts the transition over from the first playlist.";
    private const string PauseToolTip = "Pause: tracks keep playing, but the playlist weights stop changing. Resume continues.";
    private const string NextToolTip = "Jumps to the peak of the playlist after the one heard most now.";
    private const string SliderToolTip = "Transition time: drag to move the transition. The clock counts only while music plays.";

    // Osvežavanje dok je prozor otvoren.
    private const int RefreshIntervalMilliseconds = 250;

    // Mere u pikselima na 96 DPI; preračunavaju se za DPI ekrana.
    private const int LogicalDpi = 96;
    private const int ClientWidth = 560;
    private const int ClientHeight = 520;
    private const int MinimumClientWidth = 420;
    private const int MinimumClientHeight = 420;
    private const int ChartMinimumHeight = 140;
    private const int Spacing = 10;
    private const int SmallSpacing = 4;
    private const int ButtonMinimumWidth = 90;

    // Koraci klizača: strelica je minut, PgUp/PgDn i klik pored klizača desetina trajanja.
    private const int SecondsPerMinute = 60;
    private const int LargeChangeDivisions = 10;

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly ToolTip _toolTip = new();
    private readonly Label _weightsLabel;
    private readonly Label _stateLabel;
    private readonly TransitionChart _chart;
    private readonly TransitionTimeSlider _slider;
    private readonly Label _timeLabel;
    private readonly Button _reset;
    private readonly Button _pause;
    private readonly Button _next;
    private readonly Label _settingsError;
    private readonly Font _boldFont;
    private readonly Icon _icon;
    private readonly List<(ISettingDefinition Definition, ISettingEditor Editor, Control Name)> _editors = [];

    private bool _isPositioned;

    public TransitionForm(IPlayer player, ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);

        _player = player;
        _settings = settings;
        _boldFont = new Font(Font, FontStyle.Bold);

        SuspendLayout();
        Text = Title;
        FormBorderStyle = FormBorderStyle.Sizable;

        // Samostalan prozor (kao Preferences i pretraga), da glavni prozor i plejlista mogu da budu ispred njega.
        MinimizeBox = true;
        MaximizeBox = false;
        _icon = Shell.AppIcon.Load();
        Icon = _icon;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(ToDevice(ClientWidth), ToDevice(ClientHeight));
        Padding = new Padding(ToDevice(Spacing));

        _weightsLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Font = _boldFont, Margin = new Padding(0, 0, ToDevice(Spacing), ToDevice(SmallSpacing)) };
        _stateLabel = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 0, 0, ToDevice(Spacing)) };
        _chart = new TransitionChart { Dock = DockStyle.Fill, MinimumSize = new Size(0, ToDevice(ChartMinimumHeight)), Margin = Padding.Empty };

        _slider = new TransitionTimeSlider { Dock = DockStyle.Fill, SmallChange = SecondsPerMinute, Margin = new Padding(0, ToDevice(SmallSpacing), 0, 0) };
        _slider.Tracking += (_, _) => RefreshView();
        _slider.Committed += (_, _) => _player.SetTransitionTime(TimeSpan.FromSeconds(_slider.Value));
        _toolTip.SetToolTip(_slider, SliderToolTip);
        _timeLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Font = _boldFont, Margin = new Padding(0, 0, 0, ToDevice(SmallSpacing)) };

        // Gore težine levo i vreme desno, pa klizač ispod grafikona ide celom širinom (podeoci ispod vrhova).
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(_weightsLabel, 0, 0);
        header.Controls.Add(_timeLabel, 1, 0);

        _reset = CreateButton(ResetButtonText, ResetToolTip, (_, _) => _player.ResetTransition());
        _pause = CreateButton(PauseText, PauseToolTip, (_, _) => TogglePause());
        _next = CreateButton(NextPlaylistText, NextToolTip, (_, _) => _player.SkipToNextPlaylist());
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, ToDevice(SmallSpacing), 0, ToDevice(Spacing)) };
        actions.Controls.AddRange([_reset, _pause, _next]);

        _settingsError = new Label { AutoSize = true, ForeColor = Color.Firebrick, Visible = false };
        var settingsBox = new GroupBox
        {
            Text = SettingsText,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(ToDevice(Spacing), ToDevice(SmallSpacing), ToDevice(Spacing), ToDevice(SmallSpacing)),
            Margin = Padding.Empty,
        };
        settingsBox.Controls.Add(BuildSettingsTable());

        var close = CreateButton(CloseText, toolTip: null, (_, _) => Hide());
        close.Anchor = AnchorStyles.Right;
        close.Margin = new Padding(0, ToDevice(Spacing), 0, 0);
        CancelButton = close;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(_stateLabel, 0, 1);
        root.Controls.Add(_chart, 0, 2);
        root.Controls.Add(_slider, 0, 3);
        root.Controls.Add(actions, 0, 4);
        root.Controls.Add(settingsBox, 0, 5);
        root.Controls.Add(close, 0, 6);
        root.RowCount = 7;

        Controls.Add(root);
        MinimumSize = SizeFromClientSize(new Size(ToDevice(MinimumClientWidth), ToDevice(MinimumClientHeight)));
        ResumeLayout();

        _refreshTimer = new System.Windows.Forms.Timer { Interval = RefreshIntervalMilliseconds };
        _refreshTimer.Tick += (_, _) => RefreshView();

        _player.StateChanged += OnPlayerStateChanged;
        _settings.Changed += OnSettingsChanged;
        SyncEditors();
        RefreshView();
    }

    /// <summary>Grafikon (za testove i snimke izgleda).</summary>
    public TransitionChart Chart => _chart;

    /// <summary>Klizač vremena tranzicije, u sekundama.</summary>
    public TransitionTimeSlider TimeSlider => _slider;

    /// <summary>Tekst dugmeta za pauzu ("Pause" ili "Resume").</summary>
    public string PauseButtonText => _pause.Text;

    /// <summary>Da li je dugme "Next playlist" aktivno (postoji plejlista posle trenutne).</summary>
    public bool CanSkip => _next.Enabled;

    /// <summary>Podešavanja tranzicije prikazana u prozoru, redom.</summary>
    public IReadOnlyList<ISettingDefinition> SettingDefinitions => [.. _editors.Select(editor => editor.Definition)];

    /// <summary>Položaj za sesiju; null dok prozor nije nijednom otvoren ni vraćen.</summary>
    public Point? SavedLocation => _isPositioned ? Location : null;

    /// <summary>Zapamćen položaj (već proveren da se vidi); prozor se tu otvara umesto na sredini.</summary>
    public void RestoreLocation(Point location)
    {
        Location = location;
        _isPositioned = true;
    }

    /// <summary>Prikazuje prozor iznad <paramref name="owner"/>-a (prvi put centriran); otvoren prozor samo dolazi napred.</summary>
    public void Open(Form owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        SyncEditors();
        RefreshView();

        if (!Visible)
        {
            if (!_isPositioned)
            {
                Location = DialogPlacement.CenterOver(owner, Size);
                _isPositioned = true;
            }

            // Bez vlasnika: glavni prozor i plejlista mogu da budu ispred ovog prozora.
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }

    /// <summary>Osvežava prikaz iz snimka plejera i podešavanja (zove ga i tajmer).</summary>
    public void RefreshView()
    {
        if (IsDisposed)
        {
            return;
        }

        var snapshot = _player.Snapshot;
        var transition = snapshot.Transition;
        var schedule = _settings.GetTransitionSchedule();
        var names = TransitionText.GetNames(snapshot);
        var playlistCount = names.Count;

        UpdateSlider(schedule, playlistCount, transition.Elapsed);

        // Dok korisnik vuče klizač, grafikon i vreme pokazuju cilj.
        var elapsed = _slider.IsInteracting ? TimeSpan.FromSeconds(_slider.Value) : transition.Elapsed;
        var weights = _slider.IsInteracting ? schedule.GetWeights(elapsed, playlistCount) : transition.Weights;

        SetText(_weightsLabel, NowPrefix + TransitionText.FormatWeights(names, weights));
        SetText(_stateLabel, TransitionText.FormatState(transition));
        SetText(_timeLabel, TransitionText.FormatProgress(elapsed, schedule.Duration));
        _chart.SetData(schedule, names, elapsed);

        SetText(_pause, transition.IsPaused ? ResumeText : PauseText);
        _reset.Enabled = transition.Elapsed > TimeSpan.Zero;
        _next.Enabled = schedule.GetNextPlaylistPeak(transition.Elapsed, playlistCount) is not null;
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _refreshTimer.Enabled = Visible;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnFormClosing(e);

        // Krstić i Alt+F4 samo sakrivaju prozor; gasi se sa glavnim.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _player.StateChanged -= OnPlayerStateChanged;
            _settings.Changed -= OnSettingsChanged;
            _refreshTimer.Dispose();
            _toolTip.Dispose();
            foreach (var (_, editor, _) in _editors)
            {
                editor.Dispose();
            }

            _boldFont.Dispose();
            _icon.Dispose();
        }

        base.Dispose(disposing);
    }

    private int ToDevice(int logical) => logical * DeviceDpi / LogicalDpi;

    private static void SetText(Control control, string text)
    {
        if (!string.Equals(control.Text, text, StringComparison.Ordinal))
        {
            control.Text = text;
        }
    }

    private Button CreateButton(string text, string? toolTip, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(ToDevice(ButtonMinimumWidth), 0),
            UseVisualStyleBackColor = true,
        };
        button.Click += onClick;
        if (toolTip is not null)
        {
            _toolTip.SetToolTip(button, toolTip);
        }

        return button;
    }

    // Isti editori kao u Preferences, za sva podešavanja grupe "Transition"; promena se primenjuje odmah.
    private TableLayoutPanel BuildSettingsTable()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Margin = Padding.Empty,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var row = 0;
        var scale = DeviceDpi / (float)LogicalDpi;
        foreach (var definition in _settings.Catalog.GetDefinitions(SettingGroups.Transition))
        {
            var editor = SettingEditors.Create(definition);
            var control = editor.Control;
            control.Scale(new SizeF(scale, scale));
            control.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(0, ToDevice(SmallSpacing), 0, 0);

            Control name;
            if (editor.ShowsName)
            {
                name = control;
                table.Controls.Add(control, 0, row);
                table.SetColumnSpan(control, 2);
            }
            else
            {
                name = new Label
                {
                    Text = definition.DisplayName + NameSuffix,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, ToDevice(SmallSpacing), ToDevice(Spacing), 0),
                };
                table.Controls.Add(name, 0, row);
                table.Controls.Add(control, 1, row);
            }

            if (!string.IsNullOrWhiteSpace(definition.Description))
            {
                _toolTip.SetToolTip(name, definition.Description);
            }

            editor.ValueChanged += (_, _) => ApplySetting(definition, editor);
            _editors.Add((definition, editor, name));
            row++;
        }

        table.Controls.Add(_settingsError, 0, row);
        table.SetColumnSpan(_settingsError, 2);
        table.RowCount = row + 1;
        return table;
    }

    private void ApplySetting(ISettingDefinition definition, ISettingEditor editor)
    {
        var result = _settings.Apply([new SettingAssignment(definition, editor.Value)]);
        _settingsError.Text = result.Succeeded ? string.Empty : string.Join(Environment.NewLine, result.Errors.Select(error => error.Message));
        _settingsError.Visible = !result.Succeeded;
        if (!result.Succeeded)
        {
            editor.Value = _settings.GetValueObject(definition);
        }

        RefreshView();
    }

    // Vrednosti i dostupnost editora prate podešavanja (promena ovde, u Preferences ili spolja).
    private void SyncEditors()
    {
        foreach (var (definition, editor, name) in _editors)
        {
            var value = _settings.GetValueObject(definition);
            if (!Equals(editor.Value, value))
            {
                editor.Value = value;
            }

            var isEnabled = _settings.IsEnabled(definition);
            editor.Enabled = isEnabled;
            name.Enabled = isEnabled;
        }
    }

    private void UpdateSlider(TransitionSchedule schedule, int playlistCount, TimeSpan elapsed)
    {
        var maximum = Math.Max(1, (int)schedule.Duration.TotalSeconds);
        if (_slider.Maximum != maximum)
        {
            _slider.Maximum = maximum;
            _slider.LargeChange = Math.Max(SecondsPerMinute, maximum / LargeChangeDivisions);
        }

        // Podeoci su na vrhovima plejlisti (ravnomerno raspoređeni), pa se vidi gde koja plejlista vlada.
        var tickFrequency = playlistCount > 1 ? Math.Max(1, maximum / (playlistCount - 1)) : maximum;
        if (_slider.TickFrequency != tickFrequency)
        {
            _slider.TickFrequency = tickFrequency;
        }

        _slider.ShowValue((int)Math.Min(maximum, elapsed.TotalSeconds));
    }

    private void TogglePause()
    {
        if (_player.Snapshot.Transition.IsPaused)
        {
            _player.ResumeTransition();
        }
        else
        {
            _player.PauseTransition();
        }
    }

    private void OnPlayerStateChanged(object? sender, EventArgs e)
    {
        if (Visible)
        {
            RefreshView();
        }
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(OnSettingsChangedOnUiThread);
        }
        else
        {
            OnSettingsChangedOnUiThread();
        }
    }

    private void OnSettingsChangedOnUiThread()
    {
        if (IsDisposed)
        {
            return;
        }

        SyncEditors();
        RefreshView();
    }
}
