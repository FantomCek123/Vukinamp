using VukinamP.Sources.Tools;

namespace VukinamP.Tests.Sources;

/// <summary>Čitanje verzije iz izlaza <c>--version</c> yt-dlp-a i Deno-a.</summary>
public sealed class ToolVersionParserTests
{
    [Theory]
    [InlineData("2025.11.12\r\n", "2025.11.12")]
    [InlineData("2025.12.08.233920\n", "2025.12.8.233920")]
    [InlineData("deno 2.5.6 (stable, release, x86_64-pc-windows-msvc)\nv8 14.0.365.4-rusty\ntypescript 5.9.2\n", "2.5.6")]
    [InlineData("tool 1.2", "1.2")]
    public void Parse_KnownOutputs(string output, string expected)
    {
        Assert.Equal(Version.Parse(expected), ToolVersionParser.Parse(output));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no version here")]
    [InlineData("42")]
    public void Parse_WithoutVersion_ReturnsNull(string output)
    {
        Assert.Null(ToolVersionParser.Parse(output));
    }

    [Fact]
    public void Versions_CompareNumerically()
    {
        Assert.True(ToolVersionParser.Parse("2025.12.1") > ExternalTools.YtDlpMinimumVersion);
        Assert.True(ToolVersionParser.Parse("2025.9.26") < ExternalTools.YtDlpMinimumVersion);
        Assert.True(ToolVersionParser.Parse("deno 1.46.3") < ExternalTools.DenoMinimumVersion);
    }
}
