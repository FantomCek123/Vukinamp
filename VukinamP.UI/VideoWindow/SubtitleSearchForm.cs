using System.ComponentModel;
using System.Globalization;
using VukinamP.Sources.Subtitles;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Prozor "Subtitles online" (kao "Check for subtitles online" u BS.Playeru): naziv, sezona, epizoda i jezik za
/// pretragu, spisak pronađenih titlova (najbolji prvi, tačno poklapanje sa zvezdicom) i "Download", koji skida izabrani
/// titl, čuva ga pored videa i odmah ga uključuje. Za pesmu traži tekst sa vremenom (lrclib.net).
/// </summary>
public sealed class SubtitleSearchForm : Form
{
    private const string VideoTitle = "Subtitles online";
    private const string SongTitle = "Lyrics online";
    private const string ExactMatchMark = "★";
    private const int MaxSeason = 99;
    private const int MaxEpisode = 999;
    private const int Gap = 6;

    private readonly SubtitleSearchService _service;
    private readonly IReadOnlyList<ISubtitleProvider> _providers;
    private readonly SubtitleSearchRequest _request;
    private readonly Func<SubtitleSearchResult, byte[], Task<string?>> _apply;
    private readonly bool _searchWhenShown;
    private readonly List<IReadOnlyList<SubtitleLanguage>> _languageChoices = [];

    private readonly TextBox _query = new() { Dock = DockStyle.Fill };
    private readonly NumericUpDown _season = new() { Maximum = MaxSeason, Width = 52 };
    private readonly NumericUpDown _episode = new() { Maximum = MaxEpisode, Width = 58 };
    private readonly ComboBox _language = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly Button _search = new() { Text = "Search", AutoSize = true };
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
    };
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Button _download = new() { Text = "Download", AutoSize = true, Enabled = false };
    private readonly Button _close = new() { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };

    private CancellationTokenSource? _work;
    private IReadOnlyList<SubtitleSearchResult> _results = [];

    /// <param name="request">Polazni upit (iz imena fajla ili tagova pesme) i jezici iz podešavanja.</param>
    /// <param name="providers">Servisi koje pretraga pita.</param>
    /// <param name="isSong">Pesma bez slike: traži se tekst pesme (bez sezone, epizode i jezika).</param>
    /// <param name="searchWhenShown">"Check for subtitles online" traži odmah; "Find subtitles manually" čeka dugme.</param>
    /// <param name="apply">Čuva skinut sadržaj i uključuje titlove; vraća putanju fajla ili null kad čuvanje ne uspe.</param>
    public SubtitleSearchForm(
        SubtitleSearchService service,
        SubtitleSearchRequest request,
        IReadOnlyList<ISubtitleProvider> providers,
        bool isSong,
        bool searchWhenShown,
        Func<SubtitleSearchResult, byte[], Task<string?>> apply)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(apply);

        _service = service;
        _request = request;
        _providers = providers;
        _apply = apply;
        _searchWhenShown = searchWhenShown;
        IsSong = isSong;

        Text = isSong ? SongTitle : VideoTitle;
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(760, 420);
        MinimumSize = new Size(520, 300);
        CancelButton = _close;

        _query.Text = request.Query;
        _season.Value = Math.Clamp(request.Season ?? 0, 0, MaxSeason);
        _episode.Value = Math.Clamp(request.Episode ?? 0, 0, MaxEpisode);
        FillLanguages(request.Languages);

        _list.Columns.Add("File", 360);
        _list.Columns.Add("Language", 110);
        _list.Columns.Add("Source", 150);
        _list.Columns.Add("Downloads", 80, HorizontalAlignment.Right);
        _list.Columns.Add("Match", 50, HorizontalAlignment.Center);

        Controls.Add(BuildLayout(isSong));

        _search.Click += async (_, _) => await RunSearchAsync().ConfigureAwait(true);
        _download.Click += async (_, _) => await DownloadSelectedAsync().ConfigureAwait(true);
        _list.DoubleClick += async (_, _) => await DownloadSelectedAsync().ConfigureAwait(true);
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.KeyDown += OnListKeyDown;
        _query.KeyDown += OnQueryKeyDown;

        _status.Text = searchWhenShown ? string.Empty : "Check the title and press Search.";
    }

    /// <summary>Pretraga teksta pesme (lrclib.net), ne titlova.</summary>
    public bool IsSong { get; }

    /// <summary>Rezultati poslednje pretrage, najbolji prvi.</summary>
    public IReadOnlyList<SubtitleSearchResult> Results => _results;

    /// <summary>Natpis stanja dole levo (za testove).</summary>
    public string StatusText => _status.Text;

    /// <summary>Fajl skinutog titla posle uspešnog "Download"; null pre toga.</summary>
    public string? SavedPath { get; private set; }

    /// <summary>Tekst upita (za testove).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string QueryText
    {
        get => _query.Text;
        set => _query.Text = value;
    }

    /// <summary>Indeks izabranog reda (za testove); −1 bez izbora.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get
        {
            // Preko stavki, ne SelectedIndices: radi i pre nego što spisak dobije ručku.
            for (var index = 0; index < _list.Items.Count; index++)
            {
                if (_list.Items[index].Selected)
                {
                    return index;
                }
            }

            return -1;
        }

        set
        {
            for (var index = 0; index < _list.Items.Count; index++)
            {
                _list.Items[index].Selected = index == value;
            }

            if (value >= 0 && value < _list.Items.Count)
            {
                _list.Items[value].Focused = true;
                _list.Items[value].EnsureVisible();
            }

            UpdateButtons();
        }
    }

    /// <summary>Pita servise po poljima prozora i puni spisak; prethodna pretraga se prekida.</summary>
    public async Task RunSearchAsync()
    {
        var work = Restart();
        var request = BuildRequest();
        _status.Text = "Searching " + string.Join(", ", _providers.Select(provider => provider.Name)) + "…";
        _search.Enabled = false;
        _download.Enabled = false;
        _list.Items.Clear();
        _results = [];

        try
        {
            var outcome = await _service.SearchAsync(request, _providers, work.Token).ConfigureAwait(true);
            if (work.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            ShowResults(outcome);
        }
        catch (OperationCanceledException)
        {
            // Novi upit ili zatvoren prozor.
        }
        finally
        {
            if (!IsDisposed)
            {
                _search.Enabled = true;
                UpdateButtons();
            }
        }
    }

    /// <summary>Skida izabrani rezultat i predaje ga plejeru; uspeh zatvara prozor.</summary>
    public async Task DownloadSelectedAsync()
    {
        var index = SelectedIndex;
        if (index < 0 || index >= _results.Count)
        {
            return;
        }

        var result = _results[index];
        var work = Restart();
        _status.Text = $"Downloading {result.FileName}…";
        _download.Enabled = false;
        _search.Enabled = false;

        try
        {
            var content = await _service.DownloadAsync(result, work.Token).ConfigureAwait(true);
            if (work.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            var saved = await _apply(result, content).ConfigureAwait(true);
            if (IsDisposed)
            {
                return;
            }

            if (saved is null)
            {
                _status.Text = "The file could not be saved (see the log).";
                return;
            }

            SavedPath = saved;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (SubtitleServiceException exception)
        {
            if (!IsDisposed)
            {
                _status.Text = "Download failed: " + exception.Message;
            }
        }
        catch (OperationCanceledException)
        {
            // Prozor je zatvoren.
        }
        finally
        {
            if (!IsDisposed)
            {
                _search.Enabled = true;
                UpdateButtons();
            }
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_searchWhenShown)
        {
            await RunSearchAsync().ConfigureAwait(true);
        }
        else
        {
            _query.Focus();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _work?.Cancel();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _work?.Cancel();
            _work?.Dispose();
            _work = null;
        }

        base.Dispose(disposing);
    }

    private static string FormatLanguages(IReadOnlyList<SubtitleLanguage> languages) =>
        string.Join(", ", languages.Select(language => SubtitleLanguages.Get(language)?.Name ?? language.ToString()));

    private CancellationTokenSource Restart()
    {
        _work?.Cancel();
        _work?.Dispose();
        _work = new CancellationTokenSource();
        return _work;
    }

    private void FillLanguages(IReadOnlyList<SubtitleLanguage> preferred)
    {
        if (preferred.Count > 0)
        {
            _languageChoices.Add(preferred);
            _language.Items.Add(FormatLanguages(preferred));
        }

        foreach (var info in SubtitleLanguages.All)
        {
            if (preferred.Count == 1 && preferred[0] == info.Language)
            {
                continue;
            }

            _languageChoices.Add([info.Language]);
            _language.Items.Add(info.Name);
        }

        _language.SelectedIndex = 0;
    }

    private SubtitleSearchRequest BuildRequest()
    {
        var query = _query.Text.Trim();
        if (IsSong)
        {
            return _request with { Query = query };
        }

        return _request with
        {
            Query = query,
            Season = _season.Value > 0 ? (int)_season.Value : null,
            Episode = _episode.Value > 0 ? (int)_episode.Value : null,
            Languages = _language.SelectedIndex >= 0 ? _languageChoices[_language.SelectedIndex] : _request.Languages,
        };
    }

    private void ShowResults(SubtitleSearchOutcome outcome)
    {
        _results = outcome.Results;
        _list.BeginUpdate();
        try
        {
            foreach (var result in _results)
            {
                var item = new ListViewItem(result.FileName);
                item.SubItems.Add(result.LanguageName);
                item.SubItems.Add(result.Provider.Name);
                item.SubItems.Add(result.Downloads > 0 ? result.Downloads.ToString("N0", CultureInfo.CurrentCulture) : string.Empty);
                item.SubItems.Add(result.IsExactMatch ? ExactMatchMark : string.Empty);
                _list.Items.Add(item);
            }
        }
        finally
        {
            _list.EndUpdate();
        }

        var text = _results.Count switch
        {
            0 => IsSong ? "No synced lyrics found." : "No subtitles found. Try another title or language.",
            1 => "Found 1. Press Download (or double-click) to use it.",
            _ => $"Found {_results.Count}. ★ marks an exact match; press Download (or double-click).",
        };
        if (outcome.Failures.Count > 0)
        {
            text += " Not answering: " + string.Join(", ", outcome.Failures.Select(failure => failure.Provider)) + ".";
        }

        _status.Text = text;
        if (_results.Count > 0)
        {
            SelectedIndex = 0;
            _list.Focus();
        }
    }

    private void UpdateButtons() => _download.Enabled = SelectedIndex >= 0 && _search.Enabled;

    private async void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            await DownloadSelectedAsync().ConfigureAwait(true);
        }
    }

    private async void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            await RunSearchAsync().ConfigureAwait(true);
        }
    }

    private TableLayoutPanel BuildLayout(bool isSong)
    {
        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        if (!isSong)
        {
            top.Controls.AddRange(
            [
                Caption("Season:"),
                _season,
                Caption("Episode:"),
                _episode,
                Caption("Language:"),
                _language,
            ]);
        }

        top.Controls.Add(_search);

        var queryRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty };
        queryRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        queryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        queryRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        queryRow.Controls.Add(Caption(isSong ? "Artist - Title:" : "Title:"), 0, 0);
        queryRow.Controls.Add(_query, 1, 0);
        queryRow.Controls.Add(top, 2, 0);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(_status, 0, 0);
        bottom.Controls.Add(_download, 1, 0);
        bottom.Controls.Add(_close, 2, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(Gap) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(queryRow, 0, 0);
        layout.Controls.Add(_list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        return layout;
    }

    private static Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        TextAlign = ContentAlignment.MiddleLeft,
        Margin = new Padding(Gap, Gap + 1, 2, 0),
    };
}
