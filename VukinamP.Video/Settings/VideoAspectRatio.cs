namespace VukinamP.Video.Settings;

/// <summary>Odnos stranica slike u prozoru "Video".</summary>
public enum VideoAspectRatio
{
    /// <summary>Kako kaže fajl (veličina slike i odnos piksela).</summary>
    Auto,

    /// <summary>16:9.</summary>
    Wide,

    /// <summary>4:3.</summary>
    Standard,

    /// <summary>Slika popunjava ceo prozor, bez crnih traka (razvučena).</summary>
    Stretch,
}
