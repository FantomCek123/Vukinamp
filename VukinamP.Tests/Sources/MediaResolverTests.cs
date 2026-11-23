using VukinamP.Core.Media;
using VukinamP.Sources.Resolving;

namespace VukinamP.Tests.Sources;

public sealed class MediaResolverTests
{
    private const string MusicPath = @"C:\Muzika\Đorđe #1.mp3";

    private static readonly LocalFileLocation LocalFile = LocalFileLocation.FromPath(MusicPath);
    private static readonly YouTubeLocation YouTubeVideo = YouTubeLocation.FromVideoId("dQw4w9WgXcQ");

    [Fact]
    public async Task LocalFile_ResolvesToItsOwnPath()
    {
        var resolver = LocalFileMediaResolver.Instance;

        var media = await resolver.ResolveAsync(LocalFile);

        Assert.True(resolver.CanResolve(LocalFile));
        Assert.Equal(MusicPath, media.FilePath);
    }

    [Fact]
    public async Task LocalFile_DoesNotResolveYouTube()
    {
        Assert.False(LocalFileMediaResolver.Instance.CanResolve(YouTubeVideo));
        await Assert.ThrowsAsync<ArgumentException>(() => LocalFileMediaResolver.Instance.ResolveAsync(YouTubeVideo));
    }

    [Fact]
    public async Task Chain_UsesResolverThatKnowsTheLocation()
    {
        var chain = new MediaResolverChain([LocalFileMediaResolver.Instance]);

        var media = await chain.ResolveAsync(LocalFile);

        Assert.True(chain.CanResolve(LocalFile));
        Assert.Equal(MusicPath, media.FilePath);
    }

    [Fact]
    public async Task Chain_WithoutResolverForLocation_ThrowsMediaOpenException()
    {
        var chain = new MediaResolverChain([LocalFileMediaResolver.Instance]);

        var exception = await Assert.ThrowsAsync<MediaOpenException>(() => chain.ResolveAsync(YouTubeVideo));

        Assert.False(chain.CanResolve(YouTubeVideo));
        Assert.Equal(MediaOpenError.Unavailable, exception.Error);
    }

    [Fact]
    public void Chain_WithNullResolver_Throws() =>
        Assert.Throws<ArgumentException>(() => new MediaResolverChain([null!]));

    [Theory]
    [InlineData("pesma.mp3")]
    [InlineData("")]
    public void PlayableMedia_RequiresFullPath(string path) =>
        Assert.ThrowsAny<ArgumentException>(() => new PlayableMedia(path));
}
