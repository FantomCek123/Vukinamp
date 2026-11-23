using System.Globalization;
using VukinamP.Core.Settings;
using VukinamP.UI.Preferences;
using VukinamP.UI.Saving;

namespace VukinamP.Tests.UI.Preferences;

public sealed class FolderListSettingEditorTests
{
    [Fact]
    public void SaveFolders_GetsFolderListEditor_StartingEmpty()
    {
        using var editor = Assert.IsType<FolderListSettingEditor>(SettingEditors.Create(SaveFoldersSetting.Instance));

        Assert.Empty(editor.Items);
        Assert.False(editor.CanRemove);
        Assert.Equal(FolderList.Empty, editor.Value);
    }

    [Fact]
    public void AddFolders_AppendsNewOnes_AndSkipsDuplicates()
    {
        using var editor = new FolderListSettingEditor(SaveFoldersSetting.Instance);
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.AddFolders([@"C:\Music", @"D:\Backup"]);
        editor.AddFolders([@"c:\music\", @"E:\USB"]);

        Assert.Equal([@"C:\Music", @"D:\Backup", @"E:\USB"], editor.Items);
        Assert.Equal(FolderList.From([@"C:\Music", @"D:\Backup", @"E:\USB"]), editor.Value);
        Assert.Equal(2, raised);
    }

    [Fact]
    public void AddFolders_OnlyDuplicates_DoesNotRaiseValueChanged()
    {
        using var editor = new FolderListSettingEditor(SaveFoldersSetting.Instance) { Value = FolderList.From([@"C:\Music"]) };
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.AddFolders([@"C:\MUSIC"]);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void RemoveSelected_RemovesChosenRows()
    {
        using var editor = new FolderListSettingEditor(SaveFoldersSetting.Instance)
        {
            Value = FolderList.From([@"C:\A", @"C:\B", @"C:\C"]),
        };
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.Select(0, 2);
        Assert.True(editor.CanRemove);
        editor.RemoveSelected();

        Assert.Equal([@"C:\B"], editor.Items);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ValueFromCode_DoesNotRaiseValueChanged()
    {
        using var editor = new FolderListSettingEditor(SaveFoldersSetting.Instance);
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.Value = FolderList.From([@"C:\Music"]);

        Assert.Equal([@"C:\Music"], editor.Items);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void ValueText_ListsFolders()
    {
        Assert.Equal(SettingValueText.NoFolders, SettingValueText.Format(SaveFoldersSetting.Instance, FolderList.Empty, CultureInfo.InvariantCulture));
        Assert.Equal(@"C:\A; D:\B", SettingValueText.Format(SaveFoldersSetting.Instance, FolderList.From([@"C:\A", @"D:\B"]), CultureInfo.InvariantCulture));
    }
}
