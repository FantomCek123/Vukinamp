using Microsoft.Extensions.Time.Testing;
using VukinamP.Audio.Settings;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Tests.Settings;
using VukinamP.UI.MainWindow;
using VukinamP.UI.Settings;
using VukinamP.UI.Visualization;

namespace VukinamP.Tests.UI.Visualization;

public sealed class VisualizationViewTests : IAsyncDisposable
{
    private static readonly int Width = MainWindowLayout.Visualization.Width;
    private static readonly int Height = MainWindowLayout.Visualization.Height;

    private readonly SettingsService _settings = new(
        new SettingsCatalog([.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VukinamP.Video.Settings.VideoSettings.All, .. UiSettings.All]),
        new FakeSettingsStore(),
        new FakeTimeProvider());

    private readonly RecordingPlayer _player = new(PlaylistSet.Empty, new TransitionSnapshot(TimeSpan.Zero, TimeSpan.FromHours(1), IsPaused: false, IsRunning: false, []));
    private readonly VisualizationView _view;

    public VisualizationViewTests()
    {
        _view = new VisualizationView(_player, _settings, Width, Height);
    }

    public ValueTask DisposeAsync() => _settings.DisposeAsync();

    [Fact]
    public void Default_IsThickSpectrumWithPeaks()
    {
        _player.Spectrum = Enumerable.Repeat(0.5f, 19).ToArray();

        var frame = _view.Update(TimeSpan.Zero);

        Assert.NotNull(frame);
        Assert.Equal(VisualizationMode.Spectrum, frame.Mode);
        Assert.Equal(SpectrumBandStyle.Thick, frame.Bands);
        Assert.Equal(19, frame.Levels.Length);
        Assert.All(frame.Levels.ToArray(), height => Assert.Equal(8, height));
        Assert.All(frame.Peaks.ToArray(), height => Assert.Equal(8, height));
    }

    [Fact]
    public void Off_GivesNoFrame()
    {
        _settings.Set(VisualizationModeSetting.Instance, VisualizationMode.Off);

        Assert.Null(_view.Update(TimeSpan.Zero));
    }

    [Fact]
    public void NoSound_BarsFallToEmpty()
    {
        _player.Spectrum = Enumerable.Repeat(1f, 19).ToArray();
        _view.Update(TimeSpan.Zero);
        _player.Spectrum = null;

        VisualizationFrame? frame = null;
        for (var i = 1; i <= 60; i++)
        {
            frame = _view.Update(TimeSpan.FromMilliseconds(33 * i));
        }

        Assert.NotNull(frame);
        Assert.All(frame.Levels.ToArray(), height => Assert.Equal(0, height));
        Assert.All(frame.Peaks.ToArray(), height => Assert.Equal(0, height));
    }

    [Fact]
    public void HiddenPeaks_AreZero_AndThinBandsFillWidth()
    {
        _settings.Set(ShowPeaksSetting.Instance, false);
        _settings.Set(SpectrumBandStyleSetting.Instance, SpectrumBandStyle.Thin);
        _player.Spectrum = Enumerable.Repeat(1f, Width).ToArray();

        var frame = _view.Update(TimeSpan.Zero)!;

        Assert.Equal(Width, frame.Levels.Length);
        Assert.All(frame.Levels.ToArray(), height => Assert.Equal(Height, height));
        Assert.All(frame.Peaks.ToArray(), height => Assert.Equal(0, height));
    }

    [Fact]
    public void Oscilloscope_MapsWaveToRows()
    {
        _settings.Set(VisualizationModeSetting.Instance, VisualizationMode.Oscilloscope);
        var wave = new float[Width];
        wave[0] = 1f;
        wave[1] = -1f;
        _player.Waveform = wave;

        var frame = _view.Update(TimeSpan.Zero)!;

        Assert.Equal(VisualizationMode.Oscilloscope, frame.Mode);
        Assert.Equal(0, frame.Levels[0]);
        Assert.Equal(Height - 1, frame.Levels[1]);
        Assert.Equal(8, frame.Levels[2]);
    }

    [Fact]
    public void SilentOscilloscope_IsEmpty()
    {
        _settings.Set(VisualizationModeSetting.Instance, VisualizationMode.Oscilloscope);

        var frame = _view.Update(TimeSpan.Zero)!;

        Assert.True(frame.Levels.IsEmpty);
    }

    [Fact]
    public void Click_CyclesSpectrumOscilloscopeOff()
    {
        Assert.Equal(VisualizationMode.Oscilloscope, VisualizationSettings.Next(VisualizationMode.Spectrum));
        Assert.Equal(VisualizationMode.Off, VisualizationSettings.Next(VisualizationMode.Oscilloscope));
        Assert.Equal(VisualizationMode.Spectrum, VisualizationSettings.Next(VisualizationMode.Off));
        Assert.Equal(MainWindowPart.Visualization, MainWindowLayout.HitTest(new System.Drawing.Point(30, 50)));
    }

    [Fact]
    public void Settings_AreOnVisualizationPage_AndSpectrumOptionsDimWithoutSpectrum()
    {
        Assert.All(VisualizationSettings.All, setting => Assert.Equal(SettingGroups.Visualization, setting.Group));
        Assert.Contains(VisualizationModeSetting.Instance, UiSettings.All);
        Assert.DoesNotContain(null, VisualizationSettings.All);

        object ValueOf(ISettingDefinition definition) =>
            definition == VisualizationModeSetting.Instance ? VisualizationMode.Oscilloscope : definition.DefaultValue;

        Assert.False(SpectrumBandStyleSetting.Instance.IsEnabled(ValueOf));
        Assert.False(PeaksFalloffSetting.Instance.IsEnabled(ValueOf));
        Assert.True(PeaksFalloffSetting.Instance.IsEnabled(definition => definition.DefaultValue));
    }
}
