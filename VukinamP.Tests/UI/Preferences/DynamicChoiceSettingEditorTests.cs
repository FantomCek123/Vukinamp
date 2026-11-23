using System.Globalization;
using VukinamP.Audio.Output;
using VukinamP.Audio.Settings;
using VukinamP.UI.Preferences;

namespace VukinamP.Tests.UI.Preferences;

public sealed class DynamicChoiceSettingEditorTests
{
    private const string Headphones = "{headphones}";
    private const string Speakers = "{speakers}";

    [Fact]
    public void Create_GivesDynamicEditor_WithDefaultSelected()
    {
        var devices = new List<AudioDeviceInfo> { new(Headphones, "Headphones") };
        using var editor = Assert.IsType<DynamicChoiceSettingEditor>(SettingEditors.Create(Setting(devices)));

        Assert.Equal(["Windows default", "Headphones"], editor.Items);
        Assert.Equal(0, editor.SelectedIndex);
        Assert.Equal(string.Empty, editor.Value);
    }

    [Fact]
    public void Select_ChangesValueAndRaisesEvent()
    {
        var devices = new List<AudioDeviceInfo> { new(Headphones, "Headphones"), new(Speakers, "Speakers") };
        using var editor = new DynamicChoiceSettingEditor(Setting(devices));
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.Select(2);

        Assert.Equal(Speakers, editor.Value);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ValueFromCode_NotConnected_ShownWithoutEvent()
    {
        using var editor = new DynamicChoiceSettingEditor(Setting([]));
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.Value = Headphones;

        Assert.Equal(["Windows default", "Unknown device (not connected)"], editor.Items);
        Assert.Equal(1, editor.SelectedIndex);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void Reload_ShowsDevicePluggedInWhileOpen()
    {
        var devices = new List<AudioDeviceInfo>();
        using var editor = new DynamicChoiceSettingEditor(Setting(devices));

        devices.Add(new AudioDeviceInfo(Headphones, "Headphones"));
        editor.Reload();

        Assert.Equal(["Windows default", "Headphones"], editor.Items);
        Assert.Equal(0, editor.SelectedIndex);
    }

    [Fact]
    public void ValueText_UsesDisplayName()
    {
        var setting = Setting([new AudioDeviceInfo(Headphones, "Headphones")]);

        Assert.Equal("Windows default", SettingValueText.Format(setting, string.Empty, CultureInfo.InvariantCulture));
        Assert.Equal("Headphones", SettingValueText.Format(setting, Headphones, CultureInfo.InvariantCulture));
    }

    private static OutputDeviceSetting Setting(List<AudioDeviceInfo> devices) => new(() => [.. devices], _ => null);
}
