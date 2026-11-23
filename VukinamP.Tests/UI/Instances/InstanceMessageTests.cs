using VukinamP.UI.Instances;

namespace VukinamP.Tests.UI.Instances;

public sealed class InstanceMessageTests
{
    [Fact]
    public void EncodeDecode_KeepsSourcesInOrder()
    {
        string[] sources = [@"C:\Muzika\Đorđe – Ćao #1.mp3", @"\\server\share\album", "https://www.youtube.com/watch?v=dQw4w9WgXcQ"];

        Assert.Equal(sources, InstanceMessage.Decode(InstanceMessage.Encode(sources)));
    }

    [Fact]
    public void NoSources_IsValidMessage()
    {
        var decoded = InstanceMessage.Decode(InstanceMessage.Encode([]));

        Assert.NotNull(decoded);
        Assert.Empty(decoded);
    }

    [Fact]
    public void Encode_SkipsBlankAndMultilineSources()
    {
        var decoded = InstanceMessage.Decode(InstanceMessage.Encode([" ", "C:\\a.mp3", "C:\\b\n.mp3", "C:\\c.mp3"]));

        Assert.Equal(["C:\\a.mp3", "C:\\c.mp3"], decoded);
    }

    [Fact]
    public void Decode_AcceptsWindowsLineBreaks()
    {
        Assert.Equal(["C:\\a.mp3"], InstanceMessage.Decode(InstanceMessage.Header + "\r\nC:\\a.mp3\r\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("C:\\a.mp3")]
    [InlineData("VukinamP-open/2\nC:\\a.mp3")]
    public void Decode_UnknownFormat_Null(string message)
    {
        Assert.Null(InstanceMessage.Decode(message));
    }

    [Fact]
    public void Decode_TooManySources_Truncated()
    {
        var sources = Enumerable.Range(0, InstanceMessage.MaxSources + 5).Select(i => $"C:\\{i}.mp3").ToArray();
        var message = string.Join('\n', [InstanceMessage.Header, .. sources]);

        Assert.Equal(InstanceMessage.MaxSources, InstanceMessage.Decode(message)!.Count);
    }
}
