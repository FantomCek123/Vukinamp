using System.Text.Json;
using VukinamP.Core.Media;
using VukinamP.Sources.YouTube;

namespace VukinamP.Tests.Sources;

/// <summary>Pesme iz JSON izlaza yt-dlp-a: video, YouTube Music i plejlista sa stavkama koje se preskaču.</summary>
public sealed class YtDlpTrackReaderTests
{
    [Fact]
    public void Video_TitleAndDuration()
    {
        var tracks = YtDlpTrackReader.Read("""{"id":"dQw4w9WgXcQ","title":"Rick Astley - Never Gonna Give You Up","duration":212.4,"uploader":"Rick Astley","formats":[]}""");

        var track = Assert.Single(tracks);
        Assert.Equal(YouTubeLocation.FromVideoId("dQw4w9WgXcQ"), track.Location);
        Assert.Equal("Rick Astley - Never Gonna Give You Up", track.Title);
        Assert.Equal(string.Empty, track.Artist);
        Assert.Equal(TimeSpan.FromSeconds(212), track.Duration);
    }

    [Fact]
    public void Music_UsesArtistAndTrack()
    {
        var tracks = YtDlpTrackReader.Read("""{"id":"dQw4w9WgXcQ","title":"Never Gonna Give You Up","artist":"Rick Astley","track":"Never Gonna Give You Up (2022 Remaster)","duration":213}""");

        var track = Assert.Single(tracks);
        Assert.Equal("Rick Astley", track.Artist);
        Assert.Equal("Never Gonna Give You Up (2022 Remaster)", track.Title);
    }

    [Fact]
    public void Playlist_KeepsOrder_SkipsUnplayable()
    {
        const string Json = """
            {
              "_type": "playlist", "id": "PL1", "title": "Mix",
              "entries": [
                {"_type":"url","id":"aaaaaaaaaaa","title":"First","duration":100,"channel":"C"},
                {"_type":"url","id":"bbbbbbbbbbb","title":"[Private video]","duration":null},
                {"_type":"url","id":"ccccccccccc","title":"[Deleted video]"},
                {"_type":"url","id":"ddddddddddd","title":"Live now","live_status":"is_live"},
                {"_type":"url","id":"eeeeeeeeeee","title":"Premiere","live_status":"is_upcoming"},
                {"_type":"url","id":"bad","title":"Bad id"},
                null,
                {"_type":"url","id":"fffffffffff","title":"Last"}
              ]
            }
            """;

        var tracks = YtDlpTrackReader.Read(Json);

        Assert.Equal(["First", "Last"], tracks.Select(track => track.Title));
        Assert.Equal(TimeSpan.FromSeconds(100), tracks[0].Duration);
        Assert.Null(tracks[1].Duration);
    }

    [Fact]
    public void Playlist_WithoutEntries_IsEmpty()
    {
        Assert.Empty(YtDlpTrackReader.Read("""{"_type":"playlist","id":"PL1"}"""));
    }

    [Fact]
    public void InvalidJson_Throws()
    {
        Assert.ThrowsAny<JsonException>(() => YtDlpTrackReader.Read("not json"));
        Assert.ThrowsAny<JsonException>(() => YtDlpTrackReader.Read("[1,2]"));
    }
}
