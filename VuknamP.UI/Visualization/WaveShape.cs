namespace VuknamP.UI.Visualization;

/// <summary>Šta vizualizator crta preko slike u svakoj sličici.</summary>
public enum WaveShape
{
    /// <summary>Talasni oblik vodoravno preko cele širine, sa dva krila (uzak na sredini i ivicama).</summary>
    Horizontal,

    /// <summary>Talasni oblik kao krug oko sredine (poluprečnik prati talas).</summary>
    Circle,

    /// <summary>Spektar kao zraci iz kruga oko sredine (levo i desno u ogledalu).</summary>
    SpectrumRing,

    /// <summary>Talas prema sopstvenoj zakašnjeloj kopiji (x i y), kao Lissajous figura.</summary>
    Lissajous,

    /// <summary>Stubići spektra pri dnu slike.</summary>
    SpectrumBars,
}
