using VukinamP.Core.Settings;

namespace VukinamP.Tests.Settings;

public sealed class FolderListSettingTests
{
    private static readonly TestFolders Folders = new();

    [Fact]
    public void Default_IsEmptyAndValid()
    {
        Assert.Same(FolderList.Empty, Folders.DefaultValue);
        Assert.Equal(SettingValueKind.FolderList, Folders.Kind);
        Assert.True(Folders.Validate(FolderList.Empty).IsValid);
    }

    [Fact]
    public void Validate_AcceptsFullPaths()
    {
        Assert.True(Folders.Validate(FolderList.From([@"C:\Music", @"D:\Backup\Songs\", @"\\server\share\music"])).IsValid);
    }

    [Theory]
    [InlineData("Music")]
    [InlineData(@"Music\Rock")]
    [InlineData(" ")]
    [InlineData("")]
    [InlineData(@"C:Music")]
    public void Validate_RejectsRelativeOrEmpty(string folder) =>
        Assert.False(Folders.Validate(FolderList.From([folder])).IsValid);

    [Fact]
    public void Validate_RejectsSameFolderTwice()
    {
        var validation = Folders.Validate(FolderList.From([@"C:\Music", @"c:\music\"]));

        Assert.False(validation.IsValid);
        Assert.Contains("twice", validation.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_RejectsTooMany()
    {
        var many = Enumerable.Range(0, FolderListSetting.MaxCount + 1).Select(index => $@"C:\Folder{index}");

        Assert.False(Folders.Validate(FolderList.From(many)).IsValid);
    }

    [Fact]
    public void Json_RoundTripsAsArray()
    {
        var value = FolderList.From([@"C:\Music", @"E:\USB"]);

        var json = JsonHelper.Write(Folders, value);

        Assert.Equal("""["C:\\Music","E:\\USB"]""", json);
        Assert.True(((ISettingDefinition)Folders).TryReadJson(JsonHelper.Parse(json), out var read));
        Assert.Equal(value, read);
    }

    [Theory]
    [InlineData("\"C:\\\\Music\"")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    public void Json_WrongShape_IsNotRead(string json) =>
        Assert.False(Folders.TryReadJson(JsonHelper.Parse(json), out _));

    [Fact]
    public void Equality_IgnoresCase_ButNotOrder()
    {
        Assert.Equal(FolderList.From([@"C:\Music", @"D:\A"]), FolderList.From([@"c:\music", @"d:\a"]));
        Assert.Equal(
            FolderList.From([@"C:\Music"]).GetHashCode(),
            FolderList.From([@"c:\MUSIC"]).GetHashCode());
        Assert.NotEqual(FolderList.From([@"C:\Music", @"D:\A"]), FolderList.From([@"D:\A", @"C:\Music"]));
        Assert.Equal(FolderList.Empty, FolderList.From([]));
    }

    [Fact]
    public void Contains_IgnoresTrailingSeparator()
    {
        var list = FolderList.From([@"C:\Music\"]);

        Assert.True(list.Contains(@"c:\music"));
        Assert.False(list.Contains(@"C:\Musi"));
    }

    private sealed class TestFolders : FolderListSetting
    {
        public TestFolders()
            : base("test.folders", SettingGroups.Player, "Folders")
        {
        }
    }
}
