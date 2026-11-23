namespace VukinamP.Video.Decoding;

/// <summary>Kako se slika dekoduje.</summary>
public sealed record VideoSourceOptions
{
    public static VideoSourceOptions Default { get; } = new();

    /// <summary>
    /// Dekodovanje i pretvaranje boja na grafičkoj karti (Direct3D 11), gde drajver to podržava; inače, ili kad ne uspe,
    /// procesor. Isključuje se kad drajver pravi probleme.
    /// </summary>
    public bool UseHardwareDecoding { get; init; } = true;
}
