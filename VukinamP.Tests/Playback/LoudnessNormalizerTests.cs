using VukinamP.Core.Loudness;
using VukinamP.Playback.Normalization;

namespace VukinamP.Tests.Playback;

public sealed class LoudnessNormalizerTests
{
    private const double Precision = 1e-9;

    // Vrh od −20 dBFS: rezerva do plafona (−1 dBFS) je 19 dB, pa ne ograničava pojačanje ispod toga.
    private const double QuietPeak = 0.1;

    [Fact]
    public void LoudTrack_IsAttenuatedToTarget()
    {
        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-9.5, 1.0), NormalizationOptions.Default);

        Assert.Equal(-8.5, gain, Precision);
    }

    [Fact]
    public void VeryLoudTrack_AttenuationIsNotLimited()
    {
        var options = NormalizationOptions.Default with { TargetLoudness = NormalizationOptions.MinTargetLoudness };

        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-5, 1.0), options);

        Assert.Equal(-25, gain, Precision);
    }

    [Fact]
    public void QuietTrack_IsBoostedToTarget()
    {
        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-24, QuietPeak), NormalizationOptions.Default);

        Assert.Equal(6, gain, Precision);
    }

    [Fact]
    public void Boost_IsLimitedToMaxBoost()
    {
        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-40, 0.01), NormalizationOptions.Default);

        Assert.Equal(NormalizationOptions.DefaultMaxBoost, gain, Precision);
    }

    [Fact]
    public void Boost_KeepsPeakBelowCeiling()
    {
        // Vrh −7 dBFS: do plafona od −1 dBFS ima 6 dB, iako bi do cilja trebalo 10 dB.
        var peak = Math.Pow(10, -7.0 / 20);

        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-28, peak), NormalizationOptions.Default);

        Assert.Equal(6, gain, 1e-6);
        Assert.True(peak * Math.Pow(10, gain / 20) <= Math.Pow(10, NormalizationOptions.DefaultPeakCeiling / 20) + 1e-9);
    }

    [Fact]
    public void PeakAboveCeiling_DoesNotAttenuateQuietTrack()
    {
        // Tiha pesma sa vrhom od 0 dBFS: plafon samo sprečava pojačavanje, ne utišava je.
        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-25, 1.0), NormalizationOptions.Default);

        Assert.Equal(0, gain);
    }

    [Fact]
    public void ZeroPeak_OnlyMaxBoostLimits()
    {
        var gain = LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-21, 0), NormalizationOptions.Default);

        Assert.Equal(3, gain, Precision);
    }

    [Fact]
    public void OtherTargetAndMaxBoost_AreUsed()
    {
        var options = new NormalizationOptions { TargetLoudness = -14, MaxBoost = 4 };

        Assert.Equal(-2, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-12, 1.0), options), Precision);
        Assert.Equal(4, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-20, QuietPeak), options), Precision);
    }

    [Fact]
    public void ZeroMaxBoost_NeverBoosts()
    {
        var options = NormalizationOptions.Default with { MaxBoost = 0 };

        Assert.Equal(0, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-30, QuietPeak), options));
        Assert.Equal(-2, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-16, 1.0), options), Precision);
    }

    [Fact]
    public void Disabled_IsZero()
    {
        Assert.Equal(0, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(-9, 1.0), NormalizationOptions.Disabled));
    }

    [Fact]
    public void NotMeasuredOrNotMeasurable_IsZero()
    {
        Assert.Equal(0, LoudnessNormalizer.GetGainDecibels(null, NormalizationOptions.Default));
        Assert.Equal(0, LoudnessNormalizer.GetGainDecibels(new TrackLoudness(null, 0), NormalizationOptions.Default));
    }

    [Fact]
    public void Options_OutOfRange_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { TargetLoudness = -31 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { TargetLoudness = -9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { MaxBoost = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { MaxBoost = 21 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { PeakCeiling = 0.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NormalizationOptions { TargetLoudness = double.NaN });
    }

    [Fact]
    public void TrackLoudness_RejectsInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackLoudness(double.NegativeInfinity, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackLoudness(-20, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrackLoudness(-20, double.NaN));
        Assert.True(new TrackLoudness(-20, 0.5).IsMeasurable);
        Assert.False(new TrackLoudness(null, 0).IsMeasurable);
    }
}
