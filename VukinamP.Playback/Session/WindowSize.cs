namespace VukinamP.Playback.Session;

/// <summary>
/// Veličina prozora u jedinicama koje bira prozor (prozor plejliste: pikseli skina, pa veličina prati uvećanje i DPI).
/// </summary>
public sealed record WindowSize(int Width, int Height)
{
    /// <summary>Najveća dimenzija koja se prihvata pri čitanju.</summary>
    public const int MaxDimension = 100_000;

    public static bool IsValid(int width, int height) =>
        width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension;
}
