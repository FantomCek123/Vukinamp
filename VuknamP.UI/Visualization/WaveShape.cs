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

    /// <summary>Talasni oblik uspravno, od vrha do dna, kroz sredinu.</summary>
    Vertical,

    /// <summary>Talasni oblik duž spirale od sredine ka ivici, koja se okreće.</summary>
    Spiral,

    /// <summary>Varnice na nasumičnim mestima; što je zvuk jači, više ih je.</summary>
    Sparks,

    /// <summary>Vodoravni i uspravni talas kroz sredinu (krst).</summary>
    Cross,

    /// <summary>Dva vodoravna talasa (na trećini i dve trećine visine), jedan obrnut.</summary>
    DoubleWave,
}
