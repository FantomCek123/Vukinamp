using VuknamP.UI.Instances;

namespace VuknamP.Tests.UI.Instances;

public sealed class InstanceKeyTests
{
    private const string User = "S-1-5-21-1000";

    [Fact]
    public void SameFolder_DifferentCaseAndTrailingSeparator_SameKey()
    {
        var a = InstanceKey.For(@"C:\Users\Ana\AppData\Local\VuknamP", User);
        var b = InstanceKey.For(@"c:\users\ana\appdata\local\vuknamp\", User);

        Assert.Equal(a, b);
    }

    [Fact]
    public void DifferentFolder_DifferentKey()
    {
        var installed = InstanceKey.For(@"C:\Users\Ana\AppData\Local\VuknamP", User);
        var portable = InstanceKey.For(@"E:\VuknamP", User);

        Assert.NotEqual(installed.MutexName, portable.MutexName);
        Assert.NotEqual(installed.PipeName, portable.PipeName);
    }

    [Fact]
    public void DifferentUser_DifferentKey()
    {
        var a = InstanceKey.For(@"E:\VuknamP", User);
        var b = InstanceKey.For(@"E:\VuknamP", "S-1-5-21-1001");

        Assert.NotEqual(a.PipeName, b.PipeName);
    }

    [Fact]
    public void Names_MutexIsSessionLocal_PipeHasNoNamespace()
    {
        var key = InstanceKey.For(@"E:\VuknamP", User);

        Assert.StartsWith(@"Local\VuknamP-", key.MutexName, StringComparison.Ordinal);
        Assert.StartsWith("VuknamP-", key.PipeName, StringComparison.Ordinal);
        Assert.DoesNotContain('\\', key.PipeName);
        Assert.EndsWith(key.PipeName, key.MutexName, StringComparison.Ordinal);
    }

    [Fact]
    public void ForCurrentUser_IsStable()
    {
        Assert.Equal(InstanceKey.ForCurrentUser(@"E:\VuknamP"), InstanceKey.ForCurrentUser(@"E:\VuknamP"));
    }
}
