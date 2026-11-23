namespace VukinamP.WinampVis;

/// <summary>
/// Jedna sličica zvuka za Winamp dodatak, u Winamp obliku: 576 vrednosti spektra i talasa po kanalu (2 kanala).
/// Spektar je 0–255 (niski tonovi prvi), talas je bajt sa znakom (−128–127) zapisan kao bajt, kao u Winampu.
/// </summary>
public sealed class VisFrame
{
    public const int Samples = 576;

    public const int Channels = 2;

    public const int MaxTitleLength = 511;

    /// <summary>Spektar: kanal 0 pa kanal 1, po <see cref="Samples"/> bajtova.</summary>
    public byte[] Spectrum { get; } = new byte[Samples * Channels];

    /// <summary>Talas: kanal 0 pa kanal 1, po <see cref="Samples"/> bajtova (sa znakom).</summary>
    public byte[] Waveform { get; } = new byte[Samples * Channels];

    /// <summary>Stanje kao Winamp IPC_ISPLAYING: 1 svira, 3 pauza, 0 stoji.</summary>
    public int PlayState { get; set; }

    public int PositionMilliseconds { get; set; }

    public int LengthMilliseconds { get; set; }

    /// <summary>Naziv pesme za dodatak (MilkDrop ga ispisuje).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Puni sliku iz zvuka plejera: <paramref name="waveform"/> (−1–1) i <paramref name="spectrum"/> (0–1), po
    /// <see cref="Samples"/> vrednosti; isti zvuk ide u oba kanala. Kraći ulaz se dopunjava nulama.
    /// </summary>
    public void SetAudio(ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum)
    {
        for (var i = 0; i < Samples; i++)
        {
            var sample = i < waveform.Length ? waveform[i] : 0f;
            var wave = (byte)(sbyte)Math.Clamp((int)MathF.Round(sample * 127f), -128, 127);
            var level = i < spectrum.Length ? spectrum[i] : 0f;
            var bar = (byte)Math.Clamp((int)MathF.Round(level * 255f), 0, 255);
            for (var channel = 0; channel < Channels; channel++)
            {
                Waveform[(channel * Samples) + i] = wave;
                Spectrum[(channel * Samples) + i] = bar;
            }
        }
    }
}
