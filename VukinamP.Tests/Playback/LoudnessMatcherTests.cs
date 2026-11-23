using VukinamP.Core.Engine;
using VukinamP.Core.Loudness;
using VukinamP.Playback.Normalization;

namespace VukinamP.Tests.Playback;

public sealed class LoudnessMatcherTests
{
    private const float Half = 0.5f;
    private const double Precision = 1e-9;

    private static readonly NormalizationOptions Match = NormalizationOptions.Default;
    private static readonly NormalizationOptions Target = new() { Mode = NormalizationMode.Target };

    [Fact]
    public void MatchPrevious_LoudTrackAfterQuietOne_IsTurnedDownToSoundTheSame()
    {
        var previous = new LoudnessReference(-24, 1);
        var exponent = LoudnessMatcher.GetExponent(new TrackLoudness(-12, 0.9), previous, Half, Match);

        Assert.Equal(-12, LoudnessMatcher.GetGainDecibels(exponent, Half), Precision);
        Assert.True(exponent > 1);
    }

    [Fact]
    public void MatchPrevious_QuietTrackAfterLoudOne_IsTurnedUp_WithinMaxBoost()
    {
        var previous = new LoudnessReference(-10, 1);

        var gain = LoudnessMatcher.GetGainDecibels(LoudnessMatcher.GetExponent(new TrackLoudness(-15, 0.1), previous, Half, Match), Half);
        Assert.Equal(5, gain, Precision);

        // Razlika od 20 dB: pojačanje staje na najvećem (12 dB).
        var limited = LoudnessMatcher.GetGainDecibels(LoudnessMatcher.GetExponent(new TrackLoudness(-30, 0.01), previous, Half, Match), Half);
        Assert.Equal(NormalizationOptions.DefaultMaxBoost, limited, Precision);
    }

    [Fact]
    public void MatchPrevious_PreviousWasCorrected_ComparesWithHowItSounded()
    {
        // Prethodna (−12 LUFS) je bila stišana na −24 na pola slajdera; sledeća od −12 se stišava isto.
        var master = VolumeScale.ToDecibels(Half);
        var previousExponent = 1 + (-12 / master);
        var previous = new LoudnessReference(-12, previousExponent);

        var exponent = LoudnessMatcher.GetExponent(new TrackLoudness(-12, 0.9), previous, Half, Match);

        Assert.Equal(previousExponent, exponent, Precision);
    }

    [Fact]
    public void MatchPrevious_WithoutPrevious_PlaysAsIs()
    {
        Assert.Equal(1, LoudnessMatcher.GetExponent(new TrackLoudness(-12, 0.9), reference: null, Half, Match));
    }

    [Fact]
    public void Target_BringsTrackToTarget_AtCurrentSlider()
    {
        var exponent = LoudnessMatcher.GetExponent(new TrackLoudness(-24, 0.1), reference: null, Half, Target);

        Assert.Equal(6, LoudnessMatcher.GetGainDecibels(exponent, Half), Precision);
    }

    [Theory]
    [InlineData(-24.0)]
    [InlineData(-10.0)]
    public void Correction_FadesOutAtTheTop_AndAllAreSilentAtTheBottom(double loudness)
    {
        var exponent = LoudnessMatcher.GetExponent(new TrackLoudness(loudness, 0.1), reference: null, Half, Target);

        // Na vrhu svaka pesma svira punom jačinom (ukupno 0 dB).
        Assert.Equal(0, LoudnessMatcher.GetGainDecibels(exponent, 1f), Precision);

        // Ukupno (glavno + pesma) je stepen glavnog: raste ka vrhu i stiže do 0 dB zajedno sa pesmama bez ispravke.
        double Total(float volume) => VolumeScale.ToDecibels(volume) + LoudnessMatcher.GetGainDecibels(exponent, volume);
        Assert.True(Total(0.25f) < Total(Half));
        Assert.True(Total(Half) < Total(0.9f));
        Assert.Equal(exponent * VolumeScale.ToDecibels(0.75f), Total(0.75f), 1e-6);
    }

    [Fact]
    public void BoostedTrack_RisesSlowerWithTheSlider_CutTrackRisesFaster()
    {
        var boosted = LoudnessMatcher.GetExponent(new TrackLoudness(-24, 0.1), reference: null, Half, Target);
        var cut = LoudnessMatcher.GetExponent(new TrackLoudness(-10, 0.9), reference: null, Half, Target);

        Assert.True(boosted < 1);
        Assert.True(cut > 1);

        // Od pola do 3/4 slajdera: pojačana pesma dobija manje dB od pesme bez ispravke, stišana više.
        var plain = VolumeScale.ToDecibels(0.75f) - VolumeScale.ToDecibels(Half);
        Assert.True(boosted * plain < plain);
        Assert.True(cut * plain > plain);
    }

    [Fact]
    public void SliderAtTop_OrAtZero_DisabledOrUnknown_NoCorrection()
    {
        var loudness = new TrackLoudness(-24, 0.1);

        Assert.Equal(1, LoudnessMatcher.GetExponent(loudness, reference: null, 1f, Target));
        Assert.Equal(1, LoudnessMatcher.GetExponent(loudness, reference: null, 0f, Target));
        Assert.Equal(1, LoudnessMatcher.GetExponent(loudness, reference: null, Half, NormalizationOptions.Disabled));
        Assert.Equal(1, LoudnessMatcher.GetExponent(loudness: null, reference: null, Half, Target));
        Assert.Equal(0, LoudnessMatcher.GetGainDecibels(1, 0f));
    }

    [Fact]
    public void Exponent_StaysUsable_NearTheTop()
    {
        // Blizu vrha nema mesta za veliku ispravku: izložilac je ograničen.
        var exponent = LoudnessMatcher.GetExponent(new TrackLoudness(-5, 0.9), reference: null, 0.98f, Target);

        Assert.Equal(LoudnessMatcher.MaxExponent, exponent);
        Assert.InRange(LoudnessMatcher.GetGainDecibels(LoudnessMatcher.MinExponent, 0f), LoudnessMatcher.MaxGainDecibels, LoudnessMatcher.MaxGainDecibels);
        Assert.Equal(LoudnessMatcher.MinGainDecibels, LoudnessMatcher.GetGainDecibels(LoudnessMatcher.MaxExponent, 0f));
    }
}
