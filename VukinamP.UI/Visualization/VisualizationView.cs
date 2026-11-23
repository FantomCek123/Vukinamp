using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.UI.Settings;

namespace VukinamP.UI.Visualization;

/// <summary>
/// Pravi sličice displeja vizuelizacije za glavni prozor: čita spektar ili talasni oblik iz plejera, pomera stubiće
/// (<see cref="SpectrumAnimator"/>) i pretvara ih u piksele zadate veličine. Izgled bira iz podešavanja strane
/// "Visualization" pri svakoj sličici, pa promena važi odmah.
/// </summary>
public sealed class VisualizationView
{
    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly int _width;
    private readonly int _height;
    private readonly float[] _levels;
    private readonly float[] _waveform;
    private readonly byte[] _heights;
    private readonly byte[] _peaks;

    private SpectrumAnimator? _animator;
    private SpectrumBandStyle _animatorStyle;
    private TimeSpan? _lastUpdate;

    /// <param name="width">Širina displeja u pikselima skina.</param>
    /// <param name="height">Visina displeja u pikselima skina (najviše 255).</param>
    public VisualizationView(IPlayer player, ISettings settings, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, byte.MaxValue);

        _player = player;
        _settings = settings;
        _width = width;
        _height = height;
        _levels = new float[width];
        _waveform = new float[width];
        _heights = new byte[width];
        _peaks = new byte[width];
    }

    /// <summary>
    /// Sličica za trenutak <paramref name="now"/> (bilo koji sat koji raste); <see langword="null"/> kad je
    /// vizuelizacija isključena.
    /// </summary>
    public VisualizationFrame? Update(TimeSpan now)
    {
        var elapsed = _lastUpdate is { } last && now > last ? now - last : TimeSpan.Zero;
        _lastUpdate = now;

        return _settings.GetValue(VisualizationModeSetting.Instance) switch
        {
            VisualizationMode.Spectrum => UpdateSpectrum(elapsed),
            VisualizationMode.Oscilloscope => UpdateOscilloscope(),
            _ => null,
        };
    }

    private VisualizationFrame UpdateSpectrum(TimeSpan elapsed)
    {
        var style = _settings.GetValue(SpectrumBandStyleSetting.Instance);
        var count = VisualizationRasterizer.GetBandCount(style, _width);
        if (_animator is null || _animatorStyle != style)
        {
            _animator = new SpectrumAnimator(count);
            _animatorStyle = style;
        }

        var levels = _levels.AsSpan(0, count);
        _player.ReadSpectrum(levels);
        _animator.Update(
            levels,
            elapsed,
            SpectrumAnimator.GetBarFalloff(_settings.GetValue(AnalyzerFalloffSetting.Instance)),
            SpectrumAnimator.GetPeakGravity(_settings.GetValue(PeaksFalloffSetting.Instance)));

        var showPeaks = _settings.GetValue(ShowPeaksSetting.Instance);
        var bars = _animator.Bars;
        var peaks = _animator.Peaks;
        for (var i = 0; i < count; i++)
        {
            _heights[i] = ToPixels(bars[i]);
            _peaks[i] = showPeaks ? ToPixels(peaks[i]) : (byte)0;
        }

        return VisualizationFrame.Spectrum(style, _heights.AsSpan(0, count), _peaks.AsSpan(0, count));
    }

    private VisualizationFrame UpdateOscilloscope()
    {
        if (!_player.ReadWaveform(_waveform))
        {
            return VisualizationFrame.Oscilloscope([]);
        }

        var center = (_height - 1) / 2.0;
        for (var x = 0; x < _width; x++)
        {
            // Pozitivan uzorak je gore (manji red).
            var row = Math.Round(center - (_waveform[x] * (_height / 2.0)));
            _heights[x] = (byte)Math.Clamp(row, 0, _height - 1);
        }

        return VisualizationFrame.Oscilloscope(_heights);
    }

    // Stubić se vidi čim pređe pola piksela.
    private byte ToPixels(float fraction) => (byte)Math.Clamp((int)Math.Round(fraction * _height), 0, _height);
}
