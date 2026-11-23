namespace VukinamP.UI;

/// <summary>
/// Prečica u meniju u svojoj koloni desno (kao u Windowsu), a ne zalepljena uz naziv: stavke napravljene kao
/// "Naziv\tPrečica" dobijaju naziv u <c>Text</c> i prečicu u <c>ShortcutKeyDisplayString</c> (zahtev korisnika posle
/// koraka 34, ToolStrip tab ne prikazuje kao razmak).
/// </summary>
internal static class MenuShortcutText
{
    private const char Separator = '\t';

    /// <summary>Razdvaja naziv i prečicu u svim stavkama i podmenijima.</summary>
    public static void Apply(ToolStripItemCollection items)
    {
        ArgumentNullException.ThrowIfNull(items);

        foreach (ToolStripItem item in items)
        {
            if (item is not ToolStripMenuItem menuItem)
            {
                continue;
            }

            var text = menuItem.Text ?? string.Empty;
            var index = text.IndexOf(Separator, StringComparison.Ordinal);
            if (index >= 0)
            {
                menuItem.Text = text[..index];
                menuItem.ShortcutKeyDisplayString = text[(index + 1)..];
                menuItem.ShowShortcutKeys = true;
            }

            Apply(menuItem.DropDownItems);
        }
    }
}
