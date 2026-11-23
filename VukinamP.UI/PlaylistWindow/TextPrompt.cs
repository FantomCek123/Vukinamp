namespace VukinamP.UI.PlaylistWindow;

/// <summary>Mali dijalog za unos jednog reda teksta (ime plejliste, broj minuta za sleep timer).</summary>
internal static class TextPrompt
{
    private const string OkText = "OK";
    private const string CancelText = "Cancel";
    private const int ClientWidth = 340;
    private const int Margin = 12;
    private const int ButtonWidth = 80;
    private const int ButtonHeight = 26;
    private const int Gap = 8;

    /// <summary>Vraća uneto ime (bez razmaka na krajevima) ili null ako je korisnik odustao ili ostavio prazno.</summary>
    public static string? Ask(IWin32Window? owner, string title, string label, string initial)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = owner is null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
        };

        var caption = new Label { Text = label, AutoSize = true, Location = new Point(Margin, Margin) };
        var box = new TextBox
        {
            Text = initial,
            Location = new Point(Margin, caption.Bottom + Gap),
            Width = ClientWidth - (2 * Margin),
        };
        var ok = new Button
        {
            Text = OkText,
            DialogResult = DialogResult.OK,
            Size = new Size(ButtonWidth, ButtonHeight),
            Location = new Point(ClientWidth - Margin - (2 * ButtonWidth) - Gap, box.Bottom + Margin),
        };
        var cancel = new Button
        {
            Text = CancelText,
            DialogResult = DialogResult.Cancel,
            Size = new Size(ButtonWidth, ButtonHeight),
            Location = new Point(ClientWidth - Margin - ButtonWidth, box.Bottom + Margin),
        };

        form.ClientSize = new Size(ClientWidth, ok.Bottom + Margin);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.Controls.AddRange([caption, box, ok, cancel]);
        box.SelectAll();

        if (form.ShowDialog(owner) != DialogResult.OK)
        {
            return null;
        }

        var text = box.Text.Trim();
        return text.Length == 0 ? null : text;
    }
}
