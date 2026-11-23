using VukinamP.Core.Media;
using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Playlists;

namespace VukinamP.Tests.Playback;

/// <summary>Pomoćne pesme i plejliste za testove izbora; naslov za prikaz je ime fajla.</summary>
internal static class TestTracks
{
    public static Track Song(string name) => new(LocalFileLocation.FromPath($@"C:\Music\{name}.mp3"));

    /// <summary>Pesme "{prefix}1" ... "{prefix}{count}".</summary>
    public static Track[] Songs(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(i => Song($"{prefix}{i}"))];

    public static Playlist PlaylistOf(string name, params Track[] tracks) => new(PlaylistId.New(), name, tracks);

    /// <summary>Plejlista sa pesmama "{name}1" ... "{name}{count}".</summary>
    public static Playlist PlaylistOf(string name, int count) => PlaylistOf(name, Songs(name, count));

    public static string Title(Track track) => track.DisplayTitle;
}
