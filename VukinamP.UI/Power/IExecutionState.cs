namespace VukinamP.UI.Power;

/// <summary>Zahtev Windowsu da računar ne ide u spavanje (iza interfejsa zbog testova).</summary>
public interface IExecutionState
{
    /// <summary>
    /// <see langword="true"/>: računar ne ide u spavanje dok se zahtev ne povuče (ekran sme da se ugasi);
    /// <see langword="false"/>: povlači zahtev. Važi za nit koja poziva, pa se zove uvek sa iste (UI) niti.
    /// </summary>
    void SetKeepSystemAwake(bool keepAwake);
}
