using VuknamP.Core.Tracks;

namespace VuknamP.Tests;

public sealed class SolutionSmokeTests
{
    private const string ExpectedCoreAssemblyName = "VuknamP.Core";

    [Fact]
    public void CoreAssembly_IsReferencedWithExpectedName()
    {
        var name = typeof(TrackId).Assembly.GetName().Name;

        Assert.Equal(ExpectedCoreAssemblyName, name);
    }
}
