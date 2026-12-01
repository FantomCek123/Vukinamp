using VukinamP.Core.Media;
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
        var description = FileAssociationSetting.Instance.Description;

        Assert.Contains($"all {AudioFileTypes.Extensions.Count} supported audio and video formats", description, StringComparison.Ordinal);
        Assert.Contains("(MP3, M4A, FLAC, WAV, WMA, OGG, OPUS, MP4, MKV, AVI, WEBM and more)", description, StringComparison.Ordinal);
        Assert.All(FileAssociationSetting.ExampleExtensions, extension => Assert.Contains(extension, AudioFileTypes.Extensions));
    }
}
