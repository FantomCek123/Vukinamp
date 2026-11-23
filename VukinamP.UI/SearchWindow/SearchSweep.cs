namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Izbor više redova mišem u prozoru "Search" (čista logika): pritisne se red koji nije izabran i miš se vuče preko
/// redova nagore ili nadole; izabrani su svi od prvog do onog pod mišem (točkić miša pomera listu i dok se bira). Čim
/// miš ode u stranu ili izađe iz liste, izabrano se prevlači (u plejlistu, glavni prozor, Explorer).
/// </summary>
/// <remarks>
/// Provera uživo: kad se prevlačenje pokretalo tek na izlasku iz liste (ili prozora), put ukoso do glavnog prozora je
/// prelazio preko još redova i dodao 12 pesama umesto 4; zato se u stranu odmah prevlači.
/// </remarks>
public static class SearchSweep
{
    /// <summary>Koliko piksela (na 96 DPI) miš sme da ode u stranu dok se biraju redovi; dalje znači prevlačenje.</summary>
    public const int SidewaysLimit = 48;

    /// <summary>Da li je miš (pikseli liste) van redova: levo, desno, ispod liste ili iznad redova (zaglavlje).</summary>
    public static bool LeavesList(Point point, int rowsTop, Size clientSize) =>
        point.X < 0 || point.X >= clientSize.Width || point.Y < rowsTop || point.Y >= clientSize.Height;

    /// <summary>
    /// Da li biranje prelazi u prevlačenje: miš je izašao iz liste ili je otišao u stranu dalje od
    /// <paramref name="sidewaysLimit"/> od mesta gde je pritisnut. Biranje je uspravno, pa put ka plejlisti ili glavnom
    /// prozoru (obično ukoso) ne dodaje redove preko kojih miš pređe.
    /// </summary>
    public static bool StartsDrag(Point point, int pressX, int sidewaysLimit, int rowsTop, Size clientSize) =>
        LeavesList(point, rowsTop, clientSize) || Math.Abs(point.X - pressX) > sidewaysLimit;

    /// <summary>
    /// Red do koga ide izbor: red pod mišem, a u praznom delu ispod poslednjeg reda (kratka lista) poslednji; −1 kad je
    /// lista prazna.
    /// </summary>
    public static int GetTargetIndex(int hitIndex, int count)
    {
        if (count <= 0)
        {
            return -1;
        }

        return hitIndex >= 0 ? Math.Min(hitIndex, count - 1) : count - 1;
    }

    /// <summary>Redovi od <paramref name="anchor"/> do <paramref name="target"/>, u bilo kom smeru.</summary>
    public static (int First, int Last) GetRange(int anchor, int target) =>
        anchor <= target ? (anchor, target) : (target, anchor);
}
