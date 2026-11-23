namespace VukinamP.Video.Decoding;

/// <summary>Opis video zapisa u fajlu: veličina slike, broj slika u sekundi, trajanje i kodek.</summary>
/// <param name="Width">Širina dekodovane slike u pikselima.</param>
/// <param name="Height">Visina dekodovane slike u pikselima.</param>
/// <param name="FrameRate">Slika u sekundi; nula kad fajl to ne kaže.</param>
/// <param name="PixelAspectRatio">Odnos širine i visine jednog piksela (1 za kvadratne piksele).</param>
/// <param name="Duration">Trajanje videa; nula kad nije poznato.</param>
/// <param name="Codec">Naziv kodeka za prikaz (npr. "H.264").</param>
/// <param name="IsHardwareAccelerated">Dekodovanje ide preko grafičke karte (Direct3D 11).</param>
public sealed record VideoStreamInfo(
    int Width,
    int Height,
    double FrameRate,
    double PixelAspectRatio,
    TimeSpan Duration,
    string Codec,
    bool IsHardwareAccelerated)
{
    /// <summary>Odnos stranica slike kakva treba da se vidi (širina / visina), uz nekvadratne piksele.</summary>
    public double DisplayAspectRatio => Width * (PixelAspectRatio > 0 ? PixelAspectRatio : 1) / Height;

    /// <summary>Trajanje jedne slike po broju slika u sekundi; nula kad broj nije poznat.</summary>
    public TimeSpan FrameDuration => FrameRate > 0 ? TimeSpan.FromSeconds(1 / FrameRate) : TimeSpan.Zero;
}
