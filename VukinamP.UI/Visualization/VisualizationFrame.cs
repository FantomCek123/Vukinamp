using VukinamP.UI.Settings;

namespace VukinamP.UI.Visualization;

/// <summary>
/// Jedna sličica displeja vizuelizacije, u pikselima skina. Nepromenljiva, sa jednakošću po sadržaju, pa glavni prozor
/// crta ponovo samo kad se sličica zaista promeni (stubići koji miruju ne troše procesor).
/// </summary>
public sealed class VisualizationFrame : IEquatable<VisualizationFrame>
{
    private readonly byte[] _levels;
    private readonly byte[] _peaks;

    private VisualizationFrame(VisualizationMode mode, SpectrumBandStyle bands, byte[] levels, byte[] peaks)
    {
        Mode = mode;
        Bands = bands;
        _levels = levels;
        _peaks = peaks;
    }

    /// <summary><see cref="VisualizationMode.Spectrum"/> ili <see cref="VisualizationMode.Oscilloscope"/>.</summary>
    public VisualizationMode Mode { get; }

    /// <summary>Širina stubića (samo za spektar).</summary>
    public SpectrumBandStyle Bands { get; }

    /// <summary>
    /// Spektar: visina svakog stubića u pikselima (0 je prazno). Osciloskop: red (od vrha) talasnog oblika za svaku
    /// kolonu; prazno kad se ništa ne čuje.
    /// </summary>
    public ReadOnlySpan<byte> Levels => _levels;

    /// <summary>Spektar: visina vrha iznad svakog stubića u pikselima (0 je bez vrha). Osciloskop: prazno.</summary>
    public ReadOnlySpan<byte> Peaks => _peaks;

    public static VisualizationFrame Spectrum(SpectrumBandStyle bands, ReadOnlySpan<byte> heights, ReadOnlySpan<byte> peaks)
    {
        if (peaks.Length != heights.Length)
        {
            throw new ArgumentException("Vrhova mora biti koliko i stubića.", nameof(peaks));
        }

        return new VisualizationFrame(VisualizationMode.Spectrum, bands, heights.ToArray(), peaks.ToArray());
    }

    public static VisualizationFrame Oscilloscope(ReadOnlySpan<byte> rows) =>
        new(VisualizationMode.Oscilloscope, SpectrumBandStyle.Thick, rows.ToArray(), []);

    public bool Equals(VisualizationFrame? other) =>
        other is not null
        && Mode == other.Mode
        && Bands == other.Bands
        && _levels.AsSpan().SequenceEqual(other._levels)
        && _peaks.AsSpan().SequenceEqual(other._peaks);

    public override bool Equals(object? obj) => Equals(obj as VisualizationFrame);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Mode);
        hash.Add(Bands);
        hash.AddBytes(_levels);
        hash.AddBytes(_peaks);
        return hash.ToHashCode();
    }
}
