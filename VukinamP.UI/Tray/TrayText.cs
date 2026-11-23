namespace VukinamP.UI.Tray;

/// <summary>Opis ikone u tray-u (Windows prikazuje najviše 127 znakova).</summary>
public static class TrayText
{
    public const int MaxLength = 127;

    private const string Ellipsis = "…";

    /// <summary>Tekst skraćen na <see cref="MaxLength"/> znakova, sa "…" na kraju kad je skraćen.</summary>
    public static string Fit(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length <= MaxLength)
        {
            return text;
        }

        var cut = MaxLength - Ellipsis.Length;

        // Ne seče se usred para znakova (npr. emoji u nazivu pesme).
        if (char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return string.Concat(text.AsSpan(0, cut), Ellipsis);
    }
}
