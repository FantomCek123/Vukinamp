namespace VuknamP.UI.Shortcuts;

/// <summary>Spisak svih prečica i radnji mišem sa kratkim objašnjenjem, po prozorima (kao pomoć u Winampu).</summary>
internal static class ShortcutsDialog
{
    private const string Title = "Keyboard shortcuts";
    private const string KeyColumn = "Shortcut";
    private const string NameColumn = "Action";
    private const string DescriptionColumn = "What it does";
    private const string CloseText = "Close";
    private const int KeyColumnWidth = 190;
    private const int NameColumnWidth = 140;
    private const int DescriptionColumnWidth = 440;
    private const int DialogWidth = 820;
    private const int DialogHeight = 560;
    private const int ButtonWidth = 90;
    private const int ButtonHeight = 28;
    private const int Margin = 10;

    private static readonly (ShortcutScope Scope, string Header)[] Groups =
    [
        (ShortcutScope.Everywhere, "Everywhere"),
        (ShortcutScope.MainWindow, "Main window"),
        (ShortcutScope.PlaylistEditor, "Playlist editor"),
    ];

    public static void Show(IWin32Window owner)
    {
        using var form = new Form
        {
            Text = Title,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(DialogWidth, DialogHeight),
            MinimizeBox = false,
            ShowInTaskbar = false,
            KeyPreview = true,
        };

        var list = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Location = new Point(Margin, Margin),
            Size = new Size(DialogWidth - (2 * Margin), DialogHeight - (3 * Margin) - ButtonHeight),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        };
        list.Columns.Add(KeyColumn, KeyColumnWidth);
        list.Columns.Add(NameColumn, NameColumnWidth);
        list.Columns.Add(DescriptionColumn, DescriptionColumnWidth);

        foreach (var (scope, header) in Groups)
        {
            var group = new ListViewGroup(header);
            list.Groups.Add(group);
            foreach (var shortcut in ShortcutCatalog.All.Where(shortcut => shortcut.Scope == scope))
            {
                list.Items.Add(new ListViewItem([shortcut.KeyText, shortcut.Name, shortcut.Description], group));
            }
        }

        var close = new Button
        {
            Text = CloseText,
            DialogResult = DialogResult.OK,
            Size = new Size(ButtonWidth, ButtonHeight),
            Location = new Point(DialogWidth - Margin - ButtonWidth, DialogHeight - Margin - ButtonHeight),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };

        form.Controls.AddRange([list, close]);
        form.AcceptButton = close;
        form.CancelButton = close;
        form.ShowDialog(owner);
    }
}
