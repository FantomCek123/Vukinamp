using System.Buffers.Binary;
using VukinamP.Sources.Subtitles;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources.Subtitles;

public sealed class MovieHashAndReleaseNameTests
{
    [Fact]
    public void Hash_IsSizePlusFirstAndLast64KbAsNumbers()
    {
        // 192 KB: prvi broj u fajlu je 5, poslednji 7, ostalo nule; zbir je veličina + 5 + 7.
        var bytes = new byte[3 * MovieHash.ChunkSize];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, 5);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(bytes.Length - sizeof(ulong)), 7);
        using var stream = new MemoryStream(bytes);

        Assert.Equal(((ulong)bytes.Length + 12).ToString("x16", System.Globalization.CultureInfo.InvariantCulture), MovieHash.Compute(stream));
    }

    [Fact]
    public void Hash_SmallOrMissingFile_IsNull()
    {
        using var folder = new TempDirectory();
        var small = folder.Combine("mali.mp4");
        File.WriteAllBytes(small, new byte[1000]);

        Assert.Null(MovieHash.TryCompute(small));
        Assert.Null(MovieHash.TryCompute(folder.Combine("nema.mp4")));
    }

    [Theory]
    [InlineData("Breaking.Bad.S02E03.720p.BRRip.XviD.mkv", "Breaking Bad", null, 2, 3)]
    [InlineData("Inception (2010) 1080p BluRay x264.mp4", "Inception", 2010, null, null)]
    [InlineData("the_office_3x07_hdtv.avi", "the office", null, 3, 7)]
    [InlineData("Mad Max Fury Road 2015 WEB-DL.mkv", "Mad Max Fury Road", 2015, null, null)]
    [InlineData("Ko to tamo peva.avi", "Ko to tamo peva", null, null, null)]
    [InlineData("2012.mkv", "2012", null, null, null)]
    public void ReleaseName_TitleYearSeasonEpisode(string fileName, string title, int? year, int? season, int? episode)
    {
        Assert.Equal(new ReleaseInfo(title, year, season, episode), ReleaseName.Parse(fileName));
    }

    [Fact]
    public void DownloadedFile_NextToVideo_WithLanguage_NewNumberOnlyForDifferentContent()
    {
        using var folder = new TempDirectory();
        var video = folder.Combine("Film.mp4");

        var first = DownloadedSubtitles.Save(video, "sr", "srt", "A"u8.ToArray(), fallbackFolder: null);
        var same = DownloadedSubtitles.Save(video, "sr", "srt", "A"u8.ToArray(), fallbackFolder: null);
        var other = DownloadedSubtitles.Save(video, "sr", "srt", "B"u8.ToArray(), fallbackFolder: null);
        var lyrics = DownloadedSubtitles.Save(folder.Combine("Pesma.mp3"), null, "lrc", "C"u8.ToArray(), fallbackFolder: null);

        Assert.Equal(folder.Combine("Film.sr.srt"), first);
        Assert.Equal(first, same);
        Assert.Equal(folder.Combine("Film.sr.2.srt"), other);
        Assert.Equal(folder.Combine("Pesma.lrc"), lyrics);
        Assert.Equal("B", File.ReadAllText(other));
    }

    [Fact]
    public void DownloadedFile_GoesToFallbackFolder_WhenVideoFolderIsNotWritable()
    {
        using var folder = new TempDirectory();
        var missingFolderVideo = folder.Combine("nema foldera", "Film.mp4");
        var fallback = folder.Combine("subtitles");

        var saved = DownloadedSubtitles.Save(missingFolderVideo, "en", "srt", "A"u8.ToArray(), fallback);

        Assert.Equal(Path.Combine(fallback, "Film.en.srt"), saved);
    }
}
