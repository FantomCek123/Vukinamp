using VukinamP.Core.Settings;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Shell;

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
        Assert.Contains("MP3, M4A, AAC, MP4, WAV, FLAC, WMA, AVI, MKV, MOV, M4V, WMV and 3GP", FileAssociationSetting.Instance.Description, StringComparison.Ordinal);
    }
}
