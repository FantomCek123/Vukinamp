using VukinamP.Sources.Tools;

namespace VukinamP.Tests.Sources;

/// <summary>Pronalaženje SHA-256 sume u fajlovima kontrolnih suma (sha256sum i PowerShell Get-FileHash).</summary>
public sealed class ChecksumFileTests
{
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string HashC = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";

    [Fact]
    public void Sha256Sum_ManyFiles_PicksLineOfAsset()
    {
        var content = $"{HashA}  yt-dlp\n{HashB}  yt-dlp.exe\n{HashC}  yt-dlp_x86.exe\n";

        Assert.Equal(HashB, ChecksumFile.FindSha256(content, "yt-dlp.exe"));
    }

    [Fact]
    public void Sha256Sum_BinaryMarkerAndUppercase()
    {
        var content = $"{HashA}  other.zip\r\n{HashB.ToUpperInvariant()} *deno.zip\r\n";

        Assert.Equal(HashB, ChecksumFile.FindSha256(content, "deno.zip"));
    }

    [Fact]
    public void GetFileHash_FormatList_SingleHash()
    {
        var content = $"\r\nAlgorithm : SHA256\r\nHash      : {HashB.ToUpperInvariant()}\r\nPath      : D:\\a\\deno\\deno\\target\\release\\deno-x86_64-pc-windows-msvc.zip\r\n\r\n";

        Assert.Equal(HashB, ChecksumFile.FindSha256(content, "deno-x86_64-pc-windows-msvc.zip"));
    }

    [Fact]
    public void GetFileHash_Table_PathOnSameLine()
    {
        var content = $"Algorithm       Hash                                                                   Path\r\n---------       ----                                                                   ----\r\nSHA256          {HashB.ToUpperInvariant()}       D:\\release\\deno.zip\r\n";

        Assert.Equal(HashB, ChecksumFile.FindSha256(content, "deno.zip"));
    }

    [Fact]
    public void ManyHashes_AssetMissing_ReturnsNull()
    {
        var content = $"{HashA}  a.exe\n{HashC}  c.exe\n";

        Assert.Null(ChecksumFile.FindSha256(content, "yt-dlp.exe"));
    }

    [Fact]
    public void NoHash_ReturnsNull()
    {
        Assert.Null(ChecksumFile.FindSha256("Not Found", "yt-dlp.exe"));
    }

    [Fact]
    public void SimilarName_IsNotAsset()
    {
        var content = $"{HashA}  yt-dlp.exe.zip\n{HashC}  yt-dlp.exe2\n";

        Assert.Null(ChecksumFile.FindSha256(content, "yt-dlp.exe"));
    }
}
