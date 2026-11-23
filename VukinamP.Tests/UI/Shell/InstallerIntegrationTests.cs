using VukinamP.UI.Shell;

namespace VukinamP.Tests.UI.Shell;

public sealed class InstallerIntegrationTests
{
    [Theory]
    [InlineData(new[] { "--unregister" }, true)]
    [InlineData(new[] { "--UNREGISTER" }, true)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { @"C:\Muzika\pesma.mp3" }, false)]
    [InlineData(new[] { "--unregister", @"C:\Muzika\pesma.mp3" }, false)]
    public void IsUnregister_OnlyTheSingleArgument(string[] args, bool expected) =>
        Assert.Equal(expected, InstallerIntegration.IsUnregister(args));

    [Fact]
    public void InstallerScript_UsesTheSameMutexAndArgument()
    {
        var script = File.ReadAllText(FindScript());

        Assert.Contains("AppMutex=" + InstallerIntegration.RunningMutexName, script, StringComparison.Ordinal);
        Assert.Contains("Parameters: \"" + InstallerIntegration.UnregisterArgument + "\"", script, StringComparison.Ordinal);
        Assert.Contains("PrivilegesRequired=lowest", script, StringComparison.Ordinal);
        Assert.Contains("{autoprograms}", script, StringComparison.Ordinal);
        Assert.Contains("{autodesktop}", script, StringComparison.Ordinal);
    }

    // Skripta je u korenu repozitorijuma (installer\VukinamP.iss); testovi rade iz bin foldera ispod njega.
    private static string FindScript()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "installer", "VukinamP.iss");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("installer\\VukinamP.iss nije pronađen iznad foldera testova.");
    }
}
