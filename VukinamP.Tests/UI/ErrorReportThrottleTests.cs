using VukinamP.UI.Errors;

namespace VukinamP.Tests.UI;

/// <summary>Ista greška se prijavljuje najviše jednom u prozoru, a ponavljanja se broje.</summary>
public sealed class ErrorReportThrottleTests
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(30);
    private static readonly DateTimeOffset Start = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryReport_RepeatWithinWindow_IsSuppressed_ThenReportedWithCount()
    {
        var throttle = new ErrorReportThrottle(Window);

        Assert.True(throttle.TryReport("a", Start, out var first));
        Assert.Equal(0, first);
        Assert.False(throttle.TryReport("a", Start.AddSeconds(1), out _));
        Assert.False(throttle.TryReport("a", Start.AddSeconds(29), out _));

        Assert.True(throttle.TryReport("a", Start.AddSeconds(30), out var suppressed));
        Assert.Equal(2, suppressed);

        // Brojač kreće ispočetka posle prijavljivanja.
        Assert.True(throttle.TryReport("a", Start.AddSeconds(60), out var again));
        Assert.Equal(0, again);
    }

    [Fact]
    public void TryReport_DifferentErrors_AreIndependent()
    {
        var throttle = new ErrorReportThrottle(Window);

        Assert.True(throttle.TryReport("a", Start, out _));
        Assert.True(throttle.TryReport("b", Start, out _));
        Assert.False(throttle.TryReport("a", Start, out _));
    }

    [Fact]
    public void TryReport_ManyDifferentErrors_StaysBounded_AndStillReportsNewOnes()
    {
        var throttle = new ErrorReportThrottle(Window);

        for (var i = 0; i < 1000; i++)
        {
            Assert.True(throttle.TryReport("greška " + i, Start, out _));
        }

        Assert.True(throttle.TryReport("nova", Start, out _));
    }

    [Fact]
    public void GetKey_SameTypeAndMessageFromDifferentPlaces_Differ()
    {
        var first = Capture(ThrowFromA);
        var second = Capture(ThrowFromB);
        var again = Capture(ThrowFromA);

        Assert.NotEqual(ErrorReportThrottle.GetKey(first), ErrorReportThrottle.GetKey(second));
        Assert.Equal(ErrorReportThrottle.GetKey(first), ErrorReportThrottle.GetKey(again));
    }

    private static void ThrowFromA() => throw new InvalidOperationException("kvar");

    private static void ThrowFromB() => throw new InvalidOperationException("kvar");

    private static InvalidOperationException Capture(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Izuzetak je očekivan.");
    }
}
