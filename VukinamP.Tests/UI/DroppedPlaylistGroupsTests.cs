using VukinamP.UI.PlaylistWindow;

namespace VukinamP.Tests.UI;

/// <summary>Nove plejliste od onoga što je prevučeno na prazan deo trake sa karticama.</summary>
public sealed class DroppedPlaylistGroupsTests
{
    private static readonly HashSet<string> Folders = new(StringComparer.OrdinalIgnoreCase)
    {
        @"C:\Muzika\Faith No More",
        @"C:\Muzika\Rock\",
        @"D:\",
    };

    [Fact]
    public void EachFolder_BecomesPlaylistNamedAfterIt()
    {
        var groups = DroppedPlaylistGroups.Create([@"C:\Muzika\Faith No More", @"C:\Muzika\Rock\"], Folders.Contains);

        Assert.Equal(["Faith No More", "Rock"], groups.Select(group => group.Name));
        Assert.Equal([@"C:\Muzika\Faith No More"], groups[0].Sources);
        Assert.Equal([@"C:\Muzika\Rock\"], groups[1].Sources);
    }

    [Fact]
    public void FilesAndLinks_GoTogetherIntoPlaylistNamedAfterFirstFileFolder()
    {
        var groups = DroppedPlaylistGroups.Create(
            ["https://youtu.be/abc", @"C:\Muzika\Album\01.mp3", @"C:\Muzika\Faith No More", @"C:\Drugo\02.flac"],
            Folders.Contains);

        Assert.Equal(2, groups.Count);
        Assert.Equal("Faith No More", groups[0].Name);
        Assert.Equal("Album", groups[1].Name);
        Assert.Equal(["https://youtu.be/abc", @"C:\Muzika\Album\01.mp3", @"C:\Drugo\02.flac"], groups[1].Sources);
    }

    [Fact]
    public void OnlyLinks_GetLinksName()
    {
        var group = Assert.Single(DroppedPlaylistGroups.Create(["https://youtu.be/abc", " "], Folders.Contains));

        Assert.Equal(DroppedPlaylistGroups.LinksPlaylistName, group.Name);
        Assert.Equal(["https://youtu.be/abc"], group.Sources);
    }

    [Fact]
    public void DriveRoot_IsNamedByDriveLetter()
    {
        var group = Assert.Single(DroppedPlaylistGroups.Create([@"D:\"], Folders.Contains));

        Assert.Equal("D:", group.Name);
    }

    [Fact]
    public void Nothing_GivesNoPlaylists() => Assert.Empty(DroppedPlaylistGroups.Create([], Folders.Contains));
}
