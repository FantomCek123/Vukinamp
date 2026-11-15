namespace VuknamP.UI.Visualization;

/// <summary>Kako spektrogram ređa istoriju spektra.</summary>
public enum SpectrogramLayout
{
    /// <summary>Najnoviji red dole, stariji se penju (vodopad), niski tonovi levo.</summary>
    Waterfall,

    /// <summary>Najnoviji red na sredini, stariji se šire gore i dole.</summary>
    Mirror,

    /// <summary>Najnoviji u sredini, stariji u sve većim krugovima; ugao je ton (levo i desno u ogledalu).</summary>
    Radial,
}
