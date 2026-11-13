using VuknamP.Core.Settings;
using VuknamP.UI.Settings;

namespace VuknamP.Tests.UI.Shell;

public sealed class FileAssociationSettingTests
{
    [Fact]
    public void Definition_WindowsGroupOffByDefault()
    {
        var setting = FileAssociationSetting.Instance;

        Assert.Equal("windows.fileAssociation", setting.Key);
        Assert.Equal(SettingGroups.Windows, setting.Group);
        Assert.False(setting.DefaultValue);
        Assert.Contains(setting, UiSettings.All);
    }

    [Fact]
    public void Description_ListsSupportedFormats()
    {
        Assert.Contains("MP3, M4A, AAC, MP4, WAV and FLAC", FileAssociationSetting.Instance.Description, StringComparison.Ordinal);
    }
}
