namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>Da li program Everything može da odgovara na upite.</summary>
public enum EverythingState
{
    /// <summary>Ne radi (nije instaliran ili je ugašen) ili ne prima poruke.</summary>
    Unavailable,

    /// <summary>Radi, ali još čita svoju bazu (odmah posle pokretanja).</summary>
    Loading,

    Ready,
}
