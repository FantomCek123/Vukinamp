using VukinamP.Core.Tracks;

namespace VukinamP.Tests;

public sealed class SolutionSmokeTests
{
    private const string ExpectedCoreAssemblyName = "VukinamP.Core";

    [Fact]
    public void CoreAssembly_IsReferencedWithExpectedName()
    {
        var name = typeof(TrackId).Assembly.GetName().Name;

        Assert.Equal(ExpectedCoreAssemblyName, name);
    }
}
