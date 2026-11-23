namespace VukinamP.UI.SearchWindow;

/// <summary>Red liste pretrage.</summary>
/// <param name="BaseIndex">Mesto u osnovnim rezultatima; −1 kad je red stavka iz otvorenog foldera.</param>
/// <param name="Child">Stavka iz otvorenog foldera; null za osnovni rezultat.</param>
/// <param name="AnchorIndex">Osnovni rezultat (otvoren folder) kome red pripada ili koji je; −1 van otvorenih foldera.</param>
public readonly record struct SearchRow(int BaseIndex, SearchChildRow? Child, int AnchorIndex)
{
    public bool IsChild => Child is not null;

    /// <summary>Osnovni rezultat po kome se traže stranice: sam red ili otvoren folder kome pripada.</summary>
    public int PageIndex => IsChild ? AnchorIndex : BaseIndex;
}
