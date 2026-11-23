namespace VukinamP.UI.Shortcuts;

/// <summary>Spisak svih prečica i radnji mišem sa kratkim objašnjenjem, po prozorima (kao pomoć u Winampu).</summary>
internal static class ShortcutsDialog
{
    private const string Title = "Keyboard shortcuts";
    private const string CloseText = "Close";
    private const int DialogWidth = 820;
    private const int DialogHeight = 560;
    private const int ButtonWidth = 90;
    private const int ButtonHeight = 28;
    private const int Margin = 10;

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

        var list = ShortcutList.Create();
        list.Location = new Point(Margin, Margin);
        list.Size = new Size(DialogWidth - (2 * Margin), DialogHeight - (3 * Margin) - ButtonHeight);
        list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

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
