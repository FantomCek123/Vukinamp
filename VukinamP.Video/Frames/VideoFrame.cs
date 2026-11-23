namespace VukinamP.Video.Frames;

/// <summary>
/// Jedna dekodovana slika: pikseli u formatu BGRX (32 bita, kao 32-bitni Windows DIB), red po red odozgo, bez razmaka
/// između redova (<see cref="Stride"/> je <c>Width × 4</c>), i vreme na vremenskoj osi videa.
/// </summary>
/// <remarks>Niz piksela dolazi iz <see cref="VideoFramePool"/> i vraća se u njega kad okvir više nije potreban.</remarks>
public sealed class VideoFrame
{
    public const int BytesPerPixel = 4;

    public VideoFrame(byte[] pixels, int width, int height, TimeSpan timestamp, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels.Length, width * BytesPerPixel * height, nameof(pixels));
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        Pixels = pixels;
        Width = width;
        Height = height;
        Timestamp = timestamp;
        Duration = duration;
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }

    public int Stride => Width * BytesPerPixel;

    /// <summary>Kad slika počinje da se prikazuje, na vremenskoj osi videa.</summary>
    public TimeSpan Timestamp { get; }

    public TimeSpan Duration { get; }

    /// <summary>Kad je na red sledeća slika.</summary>
    public TimeSpan End => Timestamp + Duration;
}
