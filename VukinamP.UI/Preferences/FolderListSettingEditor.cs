using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Spisak foldera (<see cref="SettingValueKind.FolderList"/>): lista i dugmad "Add…" (izbor jednog ili više foldera)
/// i "Remove" (izabrani redovi). Folder koji je već u spisku se ne dodaje ponovo.
/// </summary>
public sealed class FolderListSettingEditor : ISettingEditor
{
    private const int ListWidth = 320;
    private const int VisibleRows = 5;
    private const int ButtonWidth = 80;
    private const int ButtonSpacing = 6;
    private const string AddText = "Add…";
    private const string RemoveText = "Remove";
    private const string ChooseTitle = "Choose folders";

    private readonly TableLayoutPanel _panel;
    private readonly ListBox _list;
    private readonly Button _add;
    private readonly Button _remove;
    private readonly Func<IWin32Window?, IReadOnlyList<string>> _chooseFolders;
    private FolderList _value;

    /// <param name="definition">Podešavanje čija je vrednost <see cref="FolderList"/>.</param>
    /// <param name="chooseFolders">Bira foldere za "Add…" (za testove); podrazumevano Windows dijalog za foldere.</param>
    public FolderListSettingEditor(ISettingDefinition definition, Func<IWin32Window?, IReadOnlyList<string>>? chooseFolders = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        _chooseFolders = chooseFolders ?? ChooseWithDialog;
        _value = definition.DefaultValue as FolderList ?? FolderList.Empty;

        _list = new ListBox
        {
            Width = ListWidth,
            SelectionMode = SelectionMode.MultiExtended,
            IntegralHeight = false,
            HorizontalScrollbar = true,
            Margin = Padding.Empty,
        };
        _list.Height = (_list.ItemHeight * VisibleRows) + SystemInformation.Border3DSize.Height * 2;
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.KeyDown += OnListKeyDown;

        _add = new Button { Text = AddText, Width = ButtonWidth, Margin = Padding.Empty };
        _add.Click += (_, _) => AddFolders(_chooseFolders(_list.FindForm()));
        _remove = new Button { Text = RemoveText, Width = ButtonWidth, Margin = new Padding(0, ButtonSpacing, 0, 0) };
        _remove.Click += (_, _) => RemoveSelected();

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(ButtonSpacing, 0, 0, 0),
        };
        buttons.Controls.AddRange([_add, _remove]);

        _panel = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty,
        };
        _panel.Controls.Add(_list, 0, 0);
        _panel.Controls.Add(buttons, 1, 0);

        Reload();
    }

    public event EventHandler? ValueChanged;

    public Control Control => _panel;

    public bool ShowsName => false;

    /// <summary>Folderi kako se vide u listi, za testove.</summary>
    public IReadOnlyList<string> Items => [.. _list.Items.Cast<string>()];

    /// <summary>Da li je dugme "Remove" dostupno, za testove.</summary>
    public bool CanRemove => _remove.Enabled;

    public object Value
    {
        get => _value;
        set
        {
            _value = value as FolderList ?? throw new ArgumentException("Vrednost mora biti spisak foldera.", nameof(value));
            Reload();
        }
    }

    public bool Enabled
    {
        get => _panel.Enabled;
        set => _panel.Enabled = value;
    }

    public void Commit()
    {
        // Vrednost se menja odmah pri dodavanju i uklanjanju; nema nepotvrđenog teksta.
    }

    /// <summary>Dodaje foldere na kraj (kao "Add…"); oni koji su već u spisku se preskaču.</summary>
    public void AddFolders(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);

        var added = new List<string>(_value);
        foreach (var folder in folders)
        {
            if (!string.IsNullOrWhiteSpace(folder) && !added.Exists(existing => FolderList.IsSameFolder(existing, folder)))
            {
                added.Add(folder);
            }
        }

        SetValue(FolderList.From(added));
    }

    /// <summary>Bira redove u listi, kao korisnik (za testove).</summary>
    public void Select(params int[] indices)
    {
        ArgumentNullException.ThrowIfNull(indices);

        _list.ClearSelected();
        foreach (var index in indices)
        {
            _list.SetSelected(index, true);
        }
    }

    /// <summary>Uklanja izabrane foldere (kao "Remove" ili Delete u listi).</summary>
    public void RemoveSelected()
    {
        var selected = _list.SelectedIndices.Cast<int>().ToHashSet();
        if (selected.Count == 0)
        {
            return;
        }

        SetValue(FolderList.From(_value.Where((_, index) => !selected.Contains(index))));
    }

    public void Dispose() => _panel.Dispose();

    private static string[] ChooseWithDialog(IWin32Window? owner)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = ChooseTitle,
            UseDescriptionForTitle = true,
            Multiselect = true,
            ShowNewFolderButton = true,
        };

        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedPaths : [];
    }

    private void SetValue(FolderList value)
    {
        if (value.Equals(_value))
        {
            return;
        }

        _value = value;
        Reload();
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Reload()
    {
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            _list.Items.AddRange([.. _value.Cast<object>()]);
        }
        finally
        {
            _list.EndUpdate();
        }

        UpdateButtons();
    }

    private void UpdateButtons() => _remove.Enabled = _list.SelectedIndices.Count > 0;

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            RemoveSelected();
            e.Handled = true;
        }
    }
}
