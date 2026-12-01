using VukinamP.Core.Media;

namespace VukinamP.Tests.Core;

public sealed class AudioFileTypesTests
{
    [Theory]
    [InlineData(@"C:\Muzika\pesma.mp3")]
    [InlineData(@"C:\Muzika\PESMA.MP3")]
    [InlineData(@"C:\Muzika\pesma.m4a")]
    [InlineData(@"C:\Muzika\pesma.aac")]
    [InlineData(@"C:\Muzika\video.mp4")]
    [InlineData(@"C:\Muzika\pesma.wav")]
    [InlineData(@"C:\Muzika\pesma.Flac")]
    [InlineData(@"C:\Muzika\pesma.wma")]
    [InlineData(@"C:\Video\stari spot.AVI")]
    [InlineData(@"C:\Video\koncert.mkv")]
    [InlineData(@"C:\Video\snimak.mov")]
    [InlineData(@"C:\Video\spot.m4v")]
    [InlineData(@"C:\Video\spot.wmv")]
    [InlineData(@"C:\Video\telefon.3gp")]
    [InlineData(@"C:\Muzika\pesma.ogg")]
    [InlineData(@"C:\Muzika\pesma.opus")]
    [InlineData(@"C:\Muzika\album.ape")]
    [InlineData(@"C:\Muzika\album.wv")]
    [InlineData(@"C:\Muzika\pesma.aiff")]
    [InlineData(@"C:\Muzika\koncert.mka")]
    [InlineData(@"C:\Muzika\knjiga.m4b")]
    [InlineData(@"C:\Muzika\zvuk.ac3")]
    [InlineData(@"C:\Muzika\zvuk.dts")]
    [InlineData(@"C:\Muzika\hi-res.dsf")]
    [InlineData(@"C:\Video\klip.webm")]
    [InlineData(@"C:\Video\snimak.ts")]
    [InlineData(@"C:\Video\blu-ray.m2ts")]
    [InlineData(@"C:\Video\dvd.vob")]
    [InlineData(@"C:\Video\film.mpg")]
    [InlineData(@"C:\Video\stari.flv")]
    [InlineData(@"C:\Video\film.rmvb")]
    [InlineData(@"C:\Video\film.ogv")]
    [InlineData("pesma.mp3")]
    public void IsSupported_KnownExtension_ReturnsTrue(string path)
    {
        Assert.True(AudioFileTypes.IsSupported(path));
    }

    [Theory]
    [InlineData(@"C:\Muzika\spisak.m3u")]
    [InlineData(@"C:\Muzika\beleske.txt")]
    [InlineData(@"C:\Muzika\bez-ekstenzije")]
    [InlineData(@"C:\Muzika.mp3\folder")]
    [InlineData("")]
    public void IsSupported_OtherPaths_ReturnsFalse(string path)
    {
        Assert.False(AudioFileTypes.IsSupported(path));
    }

    [Fact]
    public void Extensions_AreLowercaseWithDotAndUnique()
    {
        Assert.NotEmpty(AudioFileTypes.Extensions);
        Assert.All(AudioFileTypes.Extensions, extension =>
        {
            Assert.StartsWith(".", extension, StringComparison.Ordinal);
            Assert.Equal(extension.ToLowerInvariant(), extension);
        });
        Assert.Equal(AudioFileTypes.Extensions.Count, AudioFileTypes.Extensions.Distinct().Count());
    }

    [Fact]
    public void Extensions_AllRecognizedByIsSupported()
    {
        Assert.All(AudioFileTypes.Extensions, extension => Assert.True(AudioFileTypes.IsSupported("a" + extension)));
    }
}
