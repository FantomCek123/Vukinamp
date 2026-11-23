namespace VukinamP.UI.Errors;

/// <summary>
/// Poruke korisniku u standardnom Windows prozoru za poruke, sa istim naslovom svuda. Folder logova se zadaje jednom,
/// pri pokretanju, pa poruke o greškama mogu da kažu gde su detalji.
/// </summary>
internal static class UserMessages
{
    public const string Caption = "VukinamP";

    private static volatile string? s_logsDirectory;

    /// <summary>Folder logova za dodatak "Details were written to the log" (composition root, pri pokretanju).</summary>
    public static string? LogsDirectory
    {
        get => s_logsDirectory;
        set => s_logsDirectory = value;
    }

    /// <summary>Upozorenje: nešto nije uspelo, a korisnik može nešto da uradi (npr. folder ne može da se pročita).</summary>
    public static void ShowWarning(IWin32Window? owner, string text) => Show(owner, text, MessageBoxIcon.Warning);

    /// <summary>Greška; tekst obično već sadrži <see cref="ErrorText.LogHint"/>.</summary>
    public static void ShowError(IWin32Window? owner, string text) => Show(owner, text, MessageBoxIcon.Error);

    private static void Show(IWin32Window? owner, string text, MessageBoxIcon icon)
    {
        if (owner is Control { IsDisposed: true })
        {
            owner = null;
        }

        if (owner is null)
        {
            MessageBox.Show(text, Caption, MessageBoxButtons.OK, icon);
        }
        else
        {
            MessageBox.Show(owner, text, Caption, MessageBoxButtons.OK, icon);
        }
    }
}
