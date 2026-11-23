namespace VukinamP.Video.Decoding;

/// <summary>Ishod čitanja jedne slike iz izvora.</summary>
public enum VideoReadStatus
{
    /// <summary>Slika je dekodovana i kopirana u okvir.</summary>
    Frame,

    /// <summary>Slika je dekodovana, ali se završava pre zadatog vremena, pa nije kopirana (kasni).</summary>
    Skipped,

    /// <summary>Video je došao do kraja.</summary>
    EndOfStream,
}
