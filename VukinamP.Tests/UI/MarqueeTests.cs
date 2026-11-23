using VukinamP.UI.MainWindow;

namespace VukinamP.Tests.UI;

public sealed class MarqueeTests
{
    private const float Area = 154;

    [Fact]
    public void TextThatFits_DoesNotMove() =>
        Assert.Equal(0, Marquee.GetOffset(100, Area, TimeSpan.FromMinutes(1)));

    [Fact]
    public void LongText_WaitsBeforeMoving()
    {
        Assert.Equal(0, Marquee.GetOffset(300, Area, TimeSpan.Zero));
        Assert.Equal(0, Marquee.GetOffset(300, Area, Marquee.StartDelay));
    }

    [Fact]
    public void LongText_MovesAtSpeedAfterDelay()
    {
        var offset = Marquee.GetOffset(300, Area, Marquee.StartDelay + TimeSpan.FromSeconds(2), speed: 20, gap: 30);

        Assert.Equal(40, offset);
    }

    [Fact]
    public void LongText_WrapsAfterTextAndGap()
    {
        // Ciklus je 300 + 30 piksela; posle 340 piksela pomak je ponovo 10.
        var offset = Marquee.GetOffset(300, Area, Marquee.StartDelay + TimeSpan.FromSeconds(17), speed: 20, gap: 30);

        Assert.Equal(10, offset);
        Assert.Equal(330, Marquee.GetRepeatOffset(300, gap: 30));
    }

    [Fact]
    public void Offset_StaysWithinCycle()
    {
        for (var seconds = 0; seconds < 200; seconds++)
        {
            Assert.InRange(Marquee.GetOffset(500, Area, TimeSpan.FromSeconds(seconds)), 0, 500 + Marquee.DefaultGap);
        }
    }
}
