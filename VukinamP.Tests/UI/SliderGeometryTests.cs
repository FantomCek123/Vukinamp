using System.Drawing;
using VukinamP.UI.MainWindow;

namespace VukinamP.Tests.UI;

public sealed class SliderGeometryTests
{
    private static readonly Rectangle Track = new(100, 50, 68, 13);
    private static readonly Size Thumb = new(14, 11);

    [Fact]
    public void GetThumb_EndsAndMiddle()
    {
        Assert.Equal(new Rectangle(100, 51, 14, 11), SliderGeometry.GetThumb(Track, Thumb, 0));
        Assert.Equal(new Rectangle(154, 51, 14, 11), SliderGeometry.GetThumb(Track, Thumb, 1));
        Assert.Equal(new Rectangle(127, 51, 14, 11), SliderGeometry.GetThumb(Track, Thumb, 0.5));
    }

    [Fact]
    public void GetThumb_ClampsFraction()
    {
        Assert.Equal(SliderGeometry.GetThumb(Track, Thumb, 0), SliderGeometry.GetThumb(Track, Thumb, -2));
        Assert.Equal(SliderGeometry.GetThumb(Track, Thumb, 1), SliderGeometry.GetThumb(Track, Thumb, 3));
    }

    [Fact]
    public void GetFraction_PutsThumbCenterOnMouse()
    {
        Assert.Equal(0, SliderGeometry.GetFraction(Track, Thumb, 107));
        Assert.Equal(1, SliderGeometry.GetFraction(Track, Thumb, 161));
        Assert.Equal(0.5, SliderGeometry.GetFraction(Track, Thumb, 134), 1e-9);
    }

    [Fact]
    public void GetFraction_OutsideTrack_IsClamped()
    {
        Assert.Equal(0, SliderGeometry.GetFraction(Track, Thumb, 0));
        Assert.Equal(1, SliderGeometry.GetFraction(Track, Thumb, 1_000));
    }

    [Fact]
    public void GetFraction_AndGetThumb_AreConsistent()
    {
        for (var x = Track.Left; x < Track.Right; x++)
        {
            var thumb = SliderGeometry.GetThumb(Track, Thumb, SliderGeometry.GetFraction(Track, Thumb, x));
            var center = thumb.X + (Thumb.Width / 2);
            Assert.InRange(center, Math.Clamp(x, 107, 161) - 1, Math.Clamp(x, 107, 161) + 1);
        }
    }

    [Theory]
    [InlineData(0.0, -1f)]
    [InlineData(1.0, 1f)]
    [InlineData(0.5, 0f)]
    [InlineData(0.52, 0f)]
    [InlineData(0.47, 0f)]
    [InlineData(0.75, 0.5f)]
    [InlineData(0.25, -0.5f)]
    public void BalanceFromFraction_SnapsNearCenter(double fraction, float expected) =>
        Assert.Equal(expected, SliderGeometry.BalanceFromFraction(fraction), 1e-6f);

    [Theory]
    [InlineData(-1f, 0.0)]
    [InlineData(0f, 0.5)]
    [InlineData(1f, 1.0)]
    [InlineData(0.5f, 0.75)]
    public void FractionFromBalance_IsInverse(float balance, double expected) =>
        Assert.Equal(expected, SliderGeometry.FractionFromBalance(balance), 1e-9);

    [Fact]
    public void PositionFraction_IsShareOfDuration_OrNullWhenUnknown()
    {
        Assert.Equal(0.25, SliderGeometry.PositionFraction(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(120))!.Value, 1e-9);
        Assert.Equal(1, SliderGeometry.PositionFraction(TimeSpan.FromSeconds(130), TimeSpan.FromSeconds(120)));
        Assert.Null(SliderGeometry.PositionFraction(TimeSpan.FromSeconds(30), null));
        Assert.Null(SliderGeometry.PositionFraction(TimeSpan.FromSeconds(30), TimeSpan.Zero));
    }
}
