using System.Globalization;
using System.Text;
using VukinamP.Core.Settings;
using VukinamP.UI.Shortcuts;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Dijalog podešavanja koji se sam gradi iz <see cref="SettingsCatalog"/>: levo strane (po jedna za svaku grupu, pa
/// spisak prečica), desno podešavanja izabrane strane, svako sa kontrolom po vrsti (<see cref="SettingEditors"/>),
/// opisom i podrazumevanom vrednošću. Novo podešavanje ili nova grupa se pojavi bez izmene dijaloga.
/// </summary>
/// <remarks>
/// <para>
/// Izmene se čuvaju u <see cref="SettingsEditSession"/> i primenjuju zajedno (OK ili Apply), pa važe odmah, bez
/// restarta. Cancel, Esc i zatvaranje prozora ih odbacuju. Kontrola podešavanja koje nema uticaja uz vrednosti iz
/// dijaloga (npr. dužina crossfade-a uz Gapless) je ugašena. Izmenjeno a neprimenjeno podešavanje i njegova strana
/// su podebljani.
/// </para>
/// <para>
/// Prozor nije modalan (plejer i prečice rade dok je otvoren) i postoji jedan: zatvaranje ga samo sakriva, pa se
/// ponovo otvara na istoj strani. Promena podešavanja spolja (npr. "Show queue" iz menija plejliste) odmah se vidi u
/// dijalogu, osim za podešavanje koje je korisnik u dijalogu već menjao.
/// </para>
/// </remarks>
public sealed class PreferencesForm : Form
{
    private const string Title = "Preferences";
    private const string OkText = "OK";
    private const string CancelText = "Cancel";
    private const string ApplyText = "Apply";
    private const string DefaultsText = "Defaults";
    private const string DefaultsToolTip = "Restores the default values on this page. They take effect with OK or Apply.";
    private const string SaveLogText = "Save log…";
    private const string SaveLogToolTip = "Saves the log, settings and system details to one ZIP file you can send with a problem report.";
    private const string NameSuffix = ":";

    private static readonly CompositeFormat DefaultFormat = CompositeFormat.Parse("Default: {0}.");
    private static readonly Color ErrorColor = Color.Firebrick;

    // Mere u pikselima na 96 DPI; preračunavaju se za DPI ekrana.
    private const int LogicalDpi = 96;
    private const int ClientWidth = 720;
    private const int ClientHeight = 500;
    private const int MinimumClientWidth = 560;
    private const int MinimumClientHeight = 360;
    private const int PageListWidth = 160;
    private const int PageItemPadding = 10;
    private const int PageTextIndent = 6;
    private const int Spacing = 10;
    private const int RowSpacing = 12;
    private const int DescriptionSpacing = 2;
    private const int ButtonMinimumWidth = 80;
    private const float HeaderFontScale = 1.25f;

    private readonly ISettings _settings;
    private readonly SettingsEditSession _session;
    private readonly IReadOnlyList<PreferencesPage> _pages;
    private readonly ListBox _pageList;
    private readonly Label _header;
    private readonly Panel _content;
    private readonly Button _ok;
    private readonly Button _cancel;
    private readonly Button _apply;
    private readonly Button _defaults;
    private readonly ToolTip _toolTip = new();
    private readonly Font _boldFont;
    private readonly Icon _icon;
    private readonly Font _headerFont;
    private readonly List<SettingRow> _rows = [];

    // Greške poslednje neuspele primene, po ključu; briše se kad korisnik promeni to podešavanje.
    private readonly Dictionary<string, string> _errors = new(StringComparer.Ordinal);

    private TableLayoutPanel? _table;
    private bool _isPositioned;

    /// <summary>Dugme "Save log…" (null kad dijalog nema tu radnju).</summary>
    public Button? SaveLogButton { get; }

    /// <param name="saveLog">"Save log…" (dijagnostika u ZIP za prijavu problema); bez njega dugmeta nema.</param>
    public PreferencesForm(ISettings settings, Action<IWin32Window>? saveLog = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _session = new SettingsEditSession(settings);
        _pages = PreferencesPages.Create(settings.Catalog);
        _boldFont = new Font(Font, FontStyle.Bold);
        _headerFont = new Font(Font.FontFamily, Font.Size * HeaderFontScale, FontStyle.Bold);

        SuspendLayout();
        Text = Title;
        FormBorderStyle = FormBorderStyle.Sizable;

        // Samostalan prozor sa svojim dugmetom na traci zadataka (prijava korisnika posle koraka 34): da pripada glavnom,
        // Windows bi ga uvek držao iznad glavnog prozora, pa klik na glavni ne bi mogao da ga podigne ispred.
        MinimizeBox = true;
        MaximizeBox = false;
        _icon = Shell.AppIcon.Load();
        Icon = _icon;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(ToDevice(ClientWidth), ToDevice(ClientHeight));
        Padding = new Padding(ToDevice(Spacing));

        _pageList = new ListBox
        {
            Dock = DockStyle.Left,
            Width = ToDevice(PageListWidth),
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
        };
        _pageList.ItemHeight = _pageList.Font.Height + ToDevice(PageItemPadding);
        _pageList.Items.AddRange([.. _pages.Select(page => (object)page.Title)]);
        _pageList.DrawItem += OnDrawPageItem;
        _pageList.SelectedIndexChanged += (_, _) => ShowSelectedPage();

        _header = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Font = _headerFont,
            Padding = new Padding(0, 0, 0, ToDevice(Spacing)),
        };
        _content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        _content.Resize += (_, _) => UpdateTableWidth();

        var pagePanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(ToDevice(Spacing), 0, 0, 0) };
        pagePanel.Controls.AddRange([_content, _header]);

        _ok = CreateButton(OkText, (_, _) => ApplyAndClose());
        _cancel = CreateButton(CancelText, (_, _) => DiscardAndHide());
        _apply = CreateButton(ApplyText, (_, _) => ApplyChanges());
        _defaults = CreateButton(DefaultsText, (_, _) => RestorePageDefaults());
        _toolTip.SetToolTip(_defaults, DefaultsToolTip);

        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        buttons.Controls.AddRange([_ok, _cancel, _apply]);
        var bottomBar = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, ToDevice(Spacing), 0, 0),
        };
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var leftButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        leftButtons.Controls.Add(_defaults);
        if (saveLog is not null)
        {
            SaveLogButton = CreateButton(SaveLogText, (_, _) => saveLog(this));
            _toolTip.SetToolTip(SaveLogButton, SaveLogToolTip);
            leftButtons.Controls.Add(SaveLogButton);
        }

        bottomBar.Controls.Add(leftButtons, 0, 0);
        bottomBar.Controls.Add(buttons, 2, 0);

        // Poslednja dodata kontrola se prva smešta: traka dole, pa spisak strana levo, pa strana preko ostatka.
        Controls.AddRange([pagePanel, _pageList, bottomBar]);
        AcceptButton = _ok;
        CancelButton = _cancel;
        MinimumSize = SizeFromClientSize(new Size(ToDevice(MinimumClientWidth), ToDevice(MinimumClientHeight)));
        ResumeLayout();

        _settings.Changed += OnSettingsChanged;
    }

    /// <summary>
    /// Prikazuje dijalog iznad <paramref name="owner"/>-a, na strani <paramref name="pageId"/> (ili na poslednjoj
    /// gledanoj). Već otvoren dijalog samo dolazi napred i zadržava izmene.
    /// </summary>
    public void Open(Form owner, string? pageId = null)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (!Visible)
        {
            _session.Revert();
            _errors.Clear();
        }

        if (pageId is null || !SelectPage(pageId))
        {
            if (_pageList.SelectedIndex < 0 && _pages.Count > 0)
            {
                _pageList.SelectedIndex = 0;
            }
        }

        RefreshState();

        if (!Visible)
        {
            if (!_isPositioned)
            {
                Location = Windows.DialogPlacement.CenterOver(owner, Size);
                _isPositioned = true;
            }

            // Bez vlasnika: glavni prozor i plejlista mogu da budu ispred podešavanja.
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }

    /// <summary>Položaj za sesiju; null dok dijalog nije nijednom otvoren ni vraćen.</summary>
    public Point? SavedLocation => _isPositioned ? Location : null;

    /// <summary>Zapamćen položaj (već proveren da se vidi); dijalog se tu otvara umesto na sredini.</summary>
    public void RestoreLocation(Point location)
    {
        Location = location;
        _isPositioned = true;
    }

    /// <summary>Strane dijaloga, redom kao u spisku levo.</summary>
    public IReadOnlyList<PreferencesPage> Pages => _pages;

    /// <summary>Broj podešavanja na prikazanoj strani.</summary>
    public int SettingRowCount => _rows.Count;

    /// <summary>Prikazuje stranu po <see cref="PreferencesPage.Id"/>; vraća da li strana postoji.</summary>
    public bool SelectPage(string pageId)
    {
        ArgumentNullException.ThrowIfNull(pageId);

        var index = IndexOfPage(pageId);
        if (index < 0)
        {
            return false;
        }

        _pageList.SelectedIndex = index;
        return true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnFormClosing(e);

        // Krstić i Alt+F4 rade kao Cancel; prozor se samo sakriva, a gasi se sa glavnim.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            DiscardAndHide();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _settings.Changed -= OnSettingsChanged;
            _toolTip.Dispose();
            _boldFont.Dispose();
            _icon.Dispose();
            _headerFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private int ToDevice(int logical) => logical * DeviceDpi / LogicalDpi;

    private Button CreateButton(string text, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(ToDevice(ButtonMinimumWidth), 0),
            UseVisualStyleBackColor = true,
        };
        button.Click += onClick;
        return button;
    }

    private int IndexOfPage(string pageId)
    {
        for (var index = 0; index < _pages.Count; index++)
        {
            if (string.Equals(_pages[index].Id, pageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private PreferencesPage? SelectedPage =>
        _pageList.SelectedIndex >= 0 && _pageList.SelectedIndex < _pages.Count ? _pages[_pageList.SelectedIndex] : null;

    private bool PageHasChanges(PreferencesPage page) =>
        page.Group is { } group && _settings.Catalog.GetDefinitions(group).Any(_session.IsModified);

    private void ShowSelectedPage()
    {
        if (SelectedPage is not { } page)
        {
            return;
        }

        _content.SuspendLayout();
        var old = _content.Controls.Cast<Control>().ToList();
        _content.Controls.Clear();
        foreach (var control in old)
        {
            control.Dispose();
        }

        foreach (var row in _rows)
        {
            row.Editor.Dispose();
        }

        _rows.Clear();
        _table = null;
        _header.Text = page.Title;

        if (page.Group is { } group)
        {
            _table = BuildSettingsTable(group);
            _content.Controls.Add(_table);
        }
        else if (page.Id == PreferencesPages.ShortcutsId)
        {
            var list = ShortcutList.Create();
            list.Dock = DockStyle.Fill;
            _content.Controls.Add(list);
        }

        _content.ResumeLayout();
        UpdateTableWidth();
        RefreshState();
    }

    private TableLayoutPanel BuildSettingsTable(SettingGroup group)
    {
        // Uz vrh strane: širina prati stranu (bez vodoravnog klizača), visina sadržaj (uspravni klizač kad ne staje).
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
        table.SuspendLayout();

        var row = 0;
        foreach (var definition in _settings.Catalog.GetDefinitions(group))
        {
            var top = row == 0 ? 0 : ToDevice(RowSpacing);
            var editor = SettingEditors.Create(definition);
            var editorControl = editor.Control;
            editorControl.Scale(new SizeF(DeviceDpi / (float)LogicalDpi, DeviceDpi / (float)LogicalDpi));

            Control nameControl;
            if (editor.ShowsName)
            {
                nameControl = editorControl;
                editorControl.Margin = new Padding(0, top, 0, 0);
                table.Controls.Add(editorControl, 0, row);
                table.SetColumnSpan(editorControl, 2);
            }
            else
            {
                nameControl = new Label
                {
                    Text = definition.DisplayName + NameSuffix,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, top, ToDevice(Spacing), 0),
                };
                editorControl.Anchor = AnchorStyles.Left;
                editorControl.Margin = new Padding(0, top, 0, 0);
                table.Controls.Add(nameControl, 0, row);
                table.Controls.Add(editorControl, 1, row);
            }

            var description = new Label
            {
                Text = GetDescription(definition),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, ToDevice(DescriptionSpacing), 0, 0),
            };
            table.Controls.Add(description, 0, row + 1);
            table.SetColumnSpan(description, 2);

            var error = new Label
            {
                AutoSize = true,
                ForeColor = ErrorColor,
                Visible = false,
                Margin = new Padding(0, ToDevice(DescriptionSpacing), 0, 0),
            };
            table.Controls.Add(error, 0, row + 2);
            table.SetColumnSpan(error, 2);

            var settingRow = new SettingRow(definition, editor, nameControl, description, error);
            editor.ValueChanged += (_, _) => OnEditorChanged(settingRow);
            _rows.Add(settingRow);
            row += 3;
        }

        table.RowCount = row;
        table.ResumeLayout();
        return table;
    }

    private static string GetDescription(ISettingDefinition definition)
    {
        var defaultText = string.Format(
            CultureInfo.CurrentCulture,
            DefaultFormat,
            SettingValueText.Format(definition, definition.DefaultValue, CultureInfo.CurrentCulture));
        return string.IsNullOrWhiteSpace(definition.Description) ? defaultText : definition.Description + " " + defaultText;
    }

    // Opisi se prelamaju u širini strane; mesto za uspravni klizač je uvek ostavljeno, da prelom ne skače.
    private void UpdateTableWidth()
    {
        if (_table is null)
        {
            return;
        }

        var width = Math.Max(0, _content.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        foreach (var row in _rows)
        {
            var wrap = new Size(width, 0);
            row.DescriptionLabel.MaximumSize = wrap;
            row.ErrorLabel.MaximumSize = wrap;
        }
    }

    private void OnEditorChanged(SettingRow row)
    {
        _session.SetValue(row.Definition, row.Editor.Value);
        _errors.Remove(row.Definition.Key);
        RefreshState();
    }

    // Kontrole prate vrednosti iz sesije: posle "Defaults", promene spolja, primene ili odbacivanja.
    private void RefreshState()
    {
        foreach (var row in _rows)
        {
            var definition = row.Definition;
            var value = _session.GetValue(definition);
            if (!Equals(row.Editor.Value, value))
            {
                row.Editor.Value = value;
            }

            var isEnabled = _session.IsEnabled(definition);
            row.Editor.Enabled = isEnabled;
            row.NameControl.Enabled = isEnabled;
            row.NameControl.Font = _session.IsModified(definition) ? _boldFont : Font;

            var error = _session.Validate(definition).Error ?? _errors.GetValueOrDefault(definition.Key);
            row.ErrorLabel.Text = error ?? string.Empty;
            row.ErrorLabel.Visible = error is not null;
        }

        _apply.Enabled = _session.HasChanges;
        _defaults.Enabled = SelectedPage?.Group is { } group
            && _settings.Catalog.GetDefinitions(group).Any(definition => !_session.IsDefault(definition));
        _pageList.Invalidate();
    }

    private void RestorePageDefaults()
    {
        if (SelectedPage?.Group is { } group)
        {
            _session.ResetToDefaults(_settings.Catalog.GetDefinitions(group));
            RefreshState();
        }
    }

    private bool ApplyChanges()
    {
        // Broj otkucan a nepotvrđen (Enter odmah posle kucanja) mora da uđe u sesiju pre primene.
        foreach (var row in _rows.ToList())
        {
            row.Editor.Commit();
        }

        var result = _session.Apply();
        _errors.Clear();
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                _errors[error.Definition.Key] = error.Message;
            }

            // Strana sa prvom greškom, da korisnik vidi šta nije u redu.
            var page = IndexOfPage(result.Errors[0].Definition.Group.Id);
            if (page >= 0 && page != _pageList.SelectedIndex)
            {
                _pageList.SelectedIndex = page;
            }
        }

        RefreshState();
        return result.Succeeded;
    }

    private void ApplyAndClose()
    {
        if (ApplyChanges())
        {
            Hide();
        }
    }

    private void DiscardAndHide()
    {
        _session.Revert();
        _errors.Clear();
        RefreshState();
        Hide();
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(SyncFromSettings);
        }
        else
        {
            SyncFromSettings();
        }
    }

    private void SyncFromSettings()
    {
        if (IsDisposed)
        {
            return;
        }

        _session.Sync();
        RefreshState();
    }

    private void OnDrawPageItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _pages.Count)
        {
            return;
        }

        e.DrawBackground();
        var page = _pages[e.Index];
        var font = PageHasChanges(page) ? _boldFont : e.Font ?? Font;
        var bounds = new Rectangle(e.Bounds.X + ToDevice(PageTextIndent), e.Bounds.Y, e.Bounds.Width - ToDevice(PageTextIndent), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            page.Title,
            font,
            bounds,
            e.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }
}
