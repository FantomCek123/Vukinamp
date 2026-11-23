using VukinamP.Core.Tracks;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Playlists;
using static VukinamP.Tests.Playback.TestTracks;

namespace VukinamP.Tests.Playback;

public sealed class ShuffleTrackOrderPolicyTests
{
    private const int SeedCount = 20;
    private const int CycleCount = 6;

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, SeedCount)];

    private static TrackOrderOptions AntiRepeat(int count) => new() { AntiRepeatCount = count };

    /// <summary>
    /// Pušta <paramref name="picks"/> pesama iz jedne plejliste onako kako to radi selector:
    /// nov ciklus kad politika to traži, pa označavanje odsvirane pesme.
    /// </summary>
    private static List<TrackOrderPick> Run(
        ShuffleTrackOrderPolicy policy,
        Playlist playlist,
        int picks,
        TrackOrderOptions options,
        PlaybackCycles? start = null)
    {
        var set = new PlaylistSet([playlist]);
        var cycles = start ?? PlaybackCycles.Empty;
        var result = new List<TrackOrderPick>(picks);

        for (var i = 0; i < picks; i++)
        {
            var pick = policy.Pick(playlist, cycles.GetCycle(playlist.Id), cycles.Recent, options);
            var track = pick.Track ?? throw new InvalidOperationException("Shuffle ne sme da stane.");

            if (pick.StartsNewCycle)
            {
                cycles = cycles.RestartCycle(playlist.Id);
            }

            cycles = cycles.MarkPlayed(track.Id, set, pickedFrom: playlist.Id);
            result.Add(pick);
        }

        return result;
    }

    private static List<TrackId> Ids(List<TrackOrderPick> picks) => [.. picks.Select(pick => pick.Track!.Id)];

    private static int MinimumRepeatGap(List<TrackId> ids)
    {
        var lastSeen = new Dictionary<TrackId, int>();
        var minimum = int.MaxValue;

        for (var i = 0; i < ids.Count; i++)
        {
            if (lastSeen.TryGetValue(ids[i], out var previous))
            {
                minimum = Math.Min(minimum, i - previous);
            }

            lastSeen[ids[i]] = i;
        }

        return minimum;
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void EveryCycle_PlaysEachTrackExactlyOnce(int seed)
    {
        const int size = 7;
        var playlist = PlaylistOf("A", size);
        var expected = playlist.Tracks.Select(track => track.Id).ToHashSet();

        var picks = Run(new ShuffleTrackOrderPolicy(new Random(seed)), playlist, size * CycleCount, TrackOrderOptions.Default);

        for (var cycle = 0; cycle < CycleCount; cycle++)
        {
            var chunk = picks.Skip(cycle * size).Take(size).ToList();

            Assert.Equal(expected, chunk.Select(pick => pick.Track!.Id).ToHashSet());
            Assert.Equal(cycle > 0, chunk[0].StartsNewCycle);
            Assert.All(chunk.Skip(1), pick => Assert.False(pick.StartsNewCycle));
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void AntiRepeat_LongPlaylist_RepeatComesOnlyAfterNOtherTracks(int seed)
    {
        const int size = 20;
        const int antiRepeat = 10;

        var picks = Run(
            new ShuffleTrackOrderPolicy(new Random(seed)), PlaylistOf("A", size), size * CycleCount, AntiRepeat(antiRepeat));

        Assert.True(MinimumRepeatGap(Ids(picks)) > antiRepeat);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void AntiRepeat_PlaylistShorterThanN_NeverSameTrackTwiceInARow(int seed)
    {
        const int size = 3;

        var picks = Run(
            new ShuffleTrackOrderPolicy(new Random(seed)), PlaylistOf("A", size), size * CycleCount, TrackOrderOptions.Default);

        Assert.True(MinimumRepeatGap(Ids(picks)) > size / 2);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void ShortPlaylist_EveryCycleGetsNewOrder(int seed)
    {
        const int size = 8;
        var playlist = PlaylistOf("A", size);

        var ids = Ids(Run(new ShuffleTrackOrderPolicy(new Random(seed)), playlist, size * CycleCount, TrackOrderOptions.Default));
        var cycles = Enumerable.Range(0, CycleCount).Select(cycle => ids.Skip(cycle * size).Take(size).ToList()).ToList();

        // Kraća plejlista od anti-repeat broja ne sme da ponavlja isti redosled u svakom ciklusu.
        Assert.True(cycles.Skip(1).Count(cycle => !cycle.SequenceEqual(cycles[0])) >= CycleCount - 2);
        Assert.True(MinimumRepeatGap(ids) > size / 2);
    }

    [Fact]
    public void ShortPlaylist_BlocksAtMostHalfOfIt()
    {
        var songs = Songs("S", 4);
        var playlist = PlaylistOf("A", songs);
        var exhausted = new PlaylistCycle(songs.Select(song => song.Id), songs[3].Id);
        var recent = new RecentTracks([.. songs.Select(song => song.Id)]);

        // N = 10, ali se blokiraju samo poslednje 2 od 4 pesme; prve dve su kandidati.
        var first = new ShuffleTrackOrderPolicy(FixedRandom.First).Pick(playlist, exhausted, recent, TrackOrderOptions.Default);
        var last = new ShuffleTrackOrderPolicy(FixedRandom.Last).Pick(playlist, exhausted, recent, TrackOrderOptions.Default);

        Assert.Equal(songs[0], first.Track);
        Assert.Equal(songs[1], last.Track);
    }

    [Fact]
    public void AllCandidatesRecent_PicksLeastRecentlyPlayed()
    {
        var songs = Songs("S", 6);
        var playlist = PlaylistOf("A", songs);

        // Neodsvirane su S5 i S6, a obe su među poslednje tri (pola plejliste) odsvirane.
        var cycle = new PlaylistCycle(songs.Take(4).Select(song => song.Id), songs[3].Id);
        var recent = new RecentTracks([songs[0].Id, songs[1].Id, songs[2].Id, songs[3].Id, songs[4].Id, songs[5].Id]);

        var pick = new ShuffleTrackOrderPolicy(FixedRandom.Last).Pick(playlist, cycle, recent, TrackOrderOptions.Default);

        Assert.Equal(songs[4], pick.Track);
        Assert.False(pick.StartsNewCycle);
    }

    [Fact]
    public void AntiRepeat_BlocksOnlyLastNTracks()
    {
        var songs = Songs("S", 2);
        var playlist = PlaylistOf("A", songs);
        var exhausted = new PlaylistCycle(songs.Select(song => song.Id), songs[1].Id);
        var recent = new RecentTracks([songs[0].Id, songs[1].Id]);
        var policy = new ShuffleTrackOrderPolicy(FixedRandom.Last);

        // Bez pravila može i poslednja odsvirana pesma; sa N = 1 ona je blokirana.
        Assert.Equal(songs[1], policy.Pick(playlist, exhausted, recent, AntiRepeat(0)).Track);
        Assert.Equal(songs[0], policy.Pick(playlist, exhausted, recent, AntiRepeat(1)).Track);
    }

    [Fact]
    public void SingleTrack_IsAlwaysPicked()
    {
        var playlist = PlaylistOf("A", 1);

        var picks = Run(new ShuffleTrackOrderPolicy(new Random(1)), playlist, 5, TrackOrderOptions.Default);

        Assert.All(picks, pick => Assert.Equal(playlist.Tracks[0], pick.Track));
        Assert.False(picks[0].StartsNewCycle);
        Assert.All(picks.Skip(1), pick => Assert.True(pick.StartsNewCycle));
    }

    [Fact]
    public void CanPick_AnyNonEmptyPlaylist_EvenWhenExhausted()
    {
        var songs = Songs("S", 2);
        var exhausted = new PlaylistCycle(songs.Select(song => song.Id), songs[1].Id);
        var policy = new ShuffleTrackOrderPolicy(new Random(1));

        Assert.True(policy.CanPick(PlaylistOf("A", songs), exhausted));
        Assert.False(policy.CanPick(PlaylistOf("Prazna"), PlaylistCycle.Empty));
    }

    [Fact]
    public void EmptyPlaylist_PicksNothing()
    {
        var pick = new ShuffleTrackOrderPolicy(new Random(1))
            .Pick(PlaylistOf("Prazna"), PlaylistCycle.Empty, RecentTracks.Empty, TrackOrderOptions.Default);

        Assert.Same(TrackOrderPick.None, pick);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void TrackPlayedFromAnotherPlaylist_IsNotCandidate(int seed)
    {
        var songs = Songs("S", 3);
        var playlist = PlaylistOf("A", songs);
        var start = new PlaybackCycles(
            [new(playlist.Id, PlaylistCycle.Empty.MarkPlayed(songs[1].Id, picked: false))], RecentTracks.Empty);

        var picks = Run(new ShuffleTrackOrderPolicy(new Random(seed)), playlist, 2, AntiRepeat(0), start);

        Assert.Equal(new HashSet<TrackId> { songs[0].Id, songs[2].Id }, Ids(picks).ToHashSet());
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void AddedTrack_MidCycle_IsPlayedInSameCycle(int seed)
    {
        var songs = Songs("S", 3);
        var added = Song("X");
        var playlist = PlaylistOf("A", songs);
        var policy = new ShuffleTrackOrderPolicy(new Random(seed));

        var first = Run(policy, playlist, 1, TrackOrderOptions.Default);
        var start = PlaybackCycles.Empty.MarkPlayed(first[0].Track!.Id, new PlaylistSet([playlist]), playlist.Id);
        var rest = Run(policy, playlist.Add(added), 3, TrackOrderOptions.Default, start);

        Assert.Contains(added.Id, Ids(rest));
        Assert.All(rest, pick => Assert.False(pick.StartsNewCycle));
    }

    [Fact]
    public void UsesRandomness_EveryTrackCanComeFirst()
    {
        const int size = 5;
        const int runs = 200;
        var playlist = PlaylistOf("A", size);

        var firsts = Enumerable.Range(0, runs)
            .Select(seed => Run(new ShuffleTrackOrderPolicy(new Random(seed)), playlist, 1, TrackOrderOptions.Default)[0].Track!.Id)
            .ToHashSet();

        Assert.Equal(size, firsts.Count);
    }

    [Fact]
    public void NullRandom_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ShuffleTrackOrderPolicy(null!));
    }
}
