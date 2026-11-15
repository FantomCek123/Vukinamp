namespace VuknamP.UI.Shortcuts;

/// <summary>
/// Spisak svih prečica i radnji mišem iz <see cref="ShortcutCatalog"/>, po prozorima. Deli ga dijalog "Keyboard
/// shortcuts" (F1) i strana u dijalogu podešavanja.
/// </summary>
internal static class ShortcutList
{
    private const string KeyColumn = "Shortcut";
    private const string NameColumn = "Action";
    private const string DescriptionColumn = "What it does";

    private const int ColumnCount = 3;

    // Udeo širine spiska za taster i naziv; opis dobija ostatak.
    private const double KeyColumnShare = 0.25;
    private const double NameColumnShare = 0.2;

    private static readonly (ShortcutScope Scope, string Header)[] Groups =
    [
        (ShortcutScope.Everywhere, "Everywhere"),
        (ShortcutScope.MainWindow, "Main window"),
        (ShortcutScope.PlaylistEditor, "Playlist editor"),
        (ShortcutScope.VideoWindow, "Video window"),
        (ShortcutScope.VisualizationWindow, "Visualization window"),
    ];

    public static ListView Create()
    {
        var list = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            ShowItemToolTips = true,
        };
        list.Columns.Add(KeyColumn);
        list.Columns.Add(NameColumn);
        list.Columns.Add(DescriptionColumn);
        list.Resize += (_, _) => FitColumns(list);
        FitColumns(list);

        foreach (var (scope, header) in Groups)
        {
            var group = new ListViewGroup(header);
            list.Groups.Add(group);
            foreach (var shortcut in ShortcutCatalog.All.Where(shortcut => shortcut.Scope == scope))
            {
                list.Items.Add(new ListViewItem([shortcut.KeyText, shortcut.Name, shortcut.Description], group));
            }
        }

        return list;
    }

    // Kolone prate širinu spiska, pa nema vodoravnog klizača; presečen opis se vidi u opisu koji iskače.
    private static void FitColumns(ListView list)
    {
        // Spisak koji se zatvara prvo izgubi kolone, pa tek onda javi promenu veličine; tada nema šta da se uklapa.
        if (list.IsDisposed || list.Disposing || list.Columns.Count < ColumnCount)
        {
            return;
        }

        var width = Math.Max(0, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        var key = (int)(width * KeyColumnShare);
        var name = (int)(width * NameColumnShare);
        list.Columns[0].Width = key;
        list.Columns[1].Width = name;
        list.Columns[2].Width = Math.Max(0, width - key - name);
    }
}
