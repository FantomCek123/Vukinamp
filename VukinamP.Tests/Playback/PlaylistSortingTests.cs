using System.Globalization;
using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

/// <summary>Sortiranje plejliste (korak 31b): ključevi, prirodan redosled brojeva, stabilnost, obrnuto i nasumično.</summary>
public sealed class PlaylistSortingTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Serbian = CultureInfo.GetCultureInfo("sr-Latn-RS");

    [Fact]
    public void Title_IgnoresCase_AndOrdersNumbersByValue()
    {
        var playlist = PlaylistOf("p", Song("track 10"), Song("Track 2"), Song("b"), Song("A"));

        var sorted = Sort(playlist, PlaylistSortOrder.Title);

        Assert.Equal(["A", "b", "Track 2", "track 10"], sorted.Tracks.Select(Title));
    }

    [Fact]
    public void Title_UsesMetadataTitle_ThenFileName()
    {
        var playlist = PlaylistOf("p", Song("zzz") with { Title = "Alpha" }, Song("beta"));

        Assert.Equal(["Alpha", "beta"], Sort(playlist, PlaylistSortOrder.Title).Tracks.Select(Title));
    }

    [Fact]
    public void Title_FollowsLanguageRules()
    {
        var playlist = PlaylistOf("p", Song("čaj"), Song("dan"), Song("cena"));

        var sorted = PlaylistSorting.Apply(playlist, PlaylistSortOrder.Title, new Random(1), Serbian);

        Assert.Equal(["cena", "čaj", "dan"], sorted.Tracks.Select(Title));
    }

    [Fact]
    public void Artist_ThenTitle_WithoutArtistLast()
    {
        var playlist = PlaylistOf(
            "p",
            Song("1") with { Artist = "Queen", Title = "B" },
            Song("2") with { Title = "No artist" },
            Song("3") with { Artist = "abba", Title = "Z" },
            Song("4") with { Artist = "Queen", Title = "A" });

        Assert.Equal(["Z", "A", "B", "No artist"], Sort(playlist, PlaylistSortOrder.Artist).Tracks.Select(Title));
    }

    [Fact]
    public void FileName_AndPath()
    {
        var a = new Track(LocalFileLocation.FromPath(@"C:\Z\a.mp3"));
        var b = new Track(LocalFileLocation.FromPath(@"C:\A\b.mp3"));
        var playlist = PlaylistOf("p", b, a);

        Assert.Equal(new[] { a, b }, Sort(playlist, PlaylistSortOrder.FileName).Tracks.ToArray());
        Assert.Equal(new[] { b, a }, Sort(PlaylistOf("p", a, b), PlaylistSortOrder.Path).Tracks.ToArray());
    }

    [Fact]
    public void Duration_ShortestFirst_UnknownLast()
    {
        var playlist = PlaylistOf(
            "p",
            Song("long") with { Duration = TimeSpan.FromMinutes(5) },
            Song("unknown"),
            Song("short") with { Duration = TimeSpan.FromMinutes(2) });

        Assert.Equal(["short", "long", "unknown"], Sort(playlist, PlaylistSortOrder.Duration).Tracks.Select(Title));
    }

    [Fact]
    public void Sort_IsStable_ForEqualKeys()
    {
        var playlist = PlaylistOf("p", Song("x1") with { Artist = "A" }, Song("x2") with { Artist = "A" }, Song("x0") with { Artist = "A" });

        // Isti izvođač, a naslov (ime fajla) odlučuje; pa isti naslov ne menja redosled.
        Assert.Equal(["x0", "x1", "x2"], Sort(playlist, PlaylistSortOrder.Artist).Tracks.Select(Title));

        var same = PlaylistOf("p", Song("a") with { Duration = TimeSpan.FromMinutes(1) }, Song("b") with { Duration = TimeSpan.FromMinutes(1) });
        Assert.Equal(["a", "b"], Sort(same, PlaylistSortOrder.Duration).Tracks.Select(Title));
    }

    [Fact]
    public void Reverse_AndAlreadySorted_KeepsInstance()
    {
        var playlist = PlaylistOf("p", 3);

        Assert.Equal(["p3", "p2", "p1"], Sort(playlist, PlaylistSortOrder.Reverse).Tracks.Select(Title));
        Assert.Same(playlist, Sort(playlist, PlaylistSortOrder.Title));
    }

    [Fact]
    public void Random_IsPermutation_AndRepeatableWithSeed()
    {
        var playlist = PlaylistOf("p", 20);

        var first = PlaylistSorting.Apply(playlist, PlaylistSortOrder.Random, new Random(7), English);
        var second = PlaylistSorting.Apply(playlist, PlaylistSortOrder.Random, new Random(7), English);

        Assert.Equal(first.Tracks.ToArray(), second.Tracks.ToArray());
        Assert.Equal(playlist.Tracks.Select(Title).Order(StringComparer.Ordinal), first.Tracks.Select(Title).Order(StringComparer.Ordinal));
        Assert.NotEqual(playlist.Tracks.Select(Title), first.Tracks.Select(Title));
        Assert.Equal(playlist.Id, first.Id);
        Assert.Equal(playlist.Name, first.Name);
    }

    [Fact]
    public void Reorder_RequiresSameTracks()
    {
        var playlist = PlaylistOf("p", 3);

        Assert.Throws<ArgumentException>(() => playlist.Reorder([playlist.Tracks[0], playlist.Tracks[1]]));
        Assert.Throws<ArgumentException>(() => playlist.Reorder([playlist.Tracks[0], playlist.Tracks[0], playlist.Tracks[1]]));
        Assert.Throws<ArgumentException>(() => playlist.Reorder([playlist.Tracks[0], playlist.Tracks[1], Song("other")]));
        Assert.Equal(["p2", "p1", "p3"], playlist.Reorder([playlist.Tracks[1], playlist.Tracks[0], playlist.Tracks[2]]).Tracks.Select(Title));
    }

    // Zahtev korisnika: sortiranje "kako su ubačene", tj. plejlista pamti prvo stanje.
    [Fact]
    public void OriginalOrder_IsRestoredAfterSeveralSorts()
    {
        var playlist = PlaylistOf("p", Song("c"), Song("a"), Song("b"));
        Assert.False(playlist.IsSorted);

        var sorted = Sort(Sort(playlist, PlaylistSortOrder.Title), PlaylistSortOrder.Reverse);
        Assert.True(sorted.IsSorted);
        Assert.Equal(["c", "b", "a"], sorted.Tracks.Select(Title));

        var restored = Sort(sorted, PlaylistSortOrder.Original);
        Assert.Equal(["c", "a", "b"], restored.Tracks.Select(Title));
        Assert.False(restored.IsSorted);
        Assert.Equal(playlist.Id, restored.Id);
    }

    [Fact]
    public void OriginalOrder_OfUnsortedPlaylist_KeepsInstance()
    {
        var playlist = PlaylistOf("p", 3);

        Assert.Same(playlist, Sort(playlist, PlaylistSortOrder.Original));
        Assert.Equal(playlist.Tracks.Select(track => track.Id), playlist.OriginalOrder.ToArray());
    }

    // Posle sortiranja: nova pesma ide na kraj prvobitnog redosleda, uklonjena nestaje, premeštanje ga ne menja.
    [Fact]
    public void OriginalOrder_FollowsAddRemoveAndIgnoresMoves()
    {
        var playlist = PlaylistOf("p", Song("c"), Song("a"), Song("b"));
        var sorted = Sort(playlist, PlaylistSortOrder.Title)
            .Insert(0, Song("d"))
            .Remove(Song("a").Id)
            .Move(0, 2);

        Assert.True(sorted.IsSorted);
        Assert.Equal(["c", "b", "d"], Sort(sorted, PlaylistSortOrder.Original).Tracks.Select(Title));
    }

    [Fact]
    public void ManualMoveBackToOriginal_IsNoLongerSorted()
    {
        var playlist = PlaylistOf("p", Song("b"), Song("a"));

        var sorted = Sort(playlist, PlaylistSortOrder.Title);
        Assert.True(sorted.IsSorted);

        Assert.False(sorted.Move(0, 1).IsSorted);
        Assert.False(sorted.Clear().IsSorted);
        Assert.True(sorted.Rename("q").IsSorted);
    }

    [Fact]
    public void WithOriginalOrder_SkipsUnknownAndAppendsMissing()
    {
        var a = Song("a");
        var b = Song("b");
        var c = Song("c");
        var playlist = PlaylistOf("p", a, b, c);

        var loaded = playlist.WithOriginalOrder([c.Id, Song("unknown").Id, a.Id]);

        Assert.True(loaded.IsSorted);
        Assert.Equal([c.Id, a.Id, b.Id], loaded.OriginalOrder.ToArray());
        Assert.False(playlist.WithOriginalOrder([a.Id, b.Id, c.Id]).IsSorted);
    }

    private static Playlist Sort(Playlist playlist, PlaylistSortOrder order) =>
        PlaylistSorting.Apply(playlist, order, new Random(1), English);
}
