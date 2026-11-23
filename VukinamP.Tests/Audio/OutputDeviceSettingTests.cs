using System.Text;
using System.Text.Json;
using VukinamP.Audio.Output;
using VukinamP.Audio.Settings;
using VukinamP.Core.Settings;

namespace VukinamP.Tests.Audio;

public sealed class OutputDeviceSettingTests
{
    private const string Headphones = "{headphones}";
    private const string Speakers = "{speakers}";

    private static readonly AudioDeviceInfo[] Devices = [new(Headphones, "Headphones (USB)"), new(Speakers, "Speakers (Realtek)")];

    [Fact]
    public void Definition_SoundGroup_DefaultIsWindowsDefault()
    {
        var setting = OutputDeviceSetting.Instance;

        Assert.Equal("sound.outputDevice", setting.Key);
        Assert.Equal(SettingGroups.Sound, setting.Group);
        Assert.Equal(SettingValueKind.DynamicChoice, setting.Kind);
        Assert.Equal(string.Empty, setting.DefaultValue);
        Assert.Contains(setting, AudioSettings.All);
    }

    [Fact]
    public void Choices_DefaultFirst_ThenConnectedDevices()
    {
        var setting = Create(Devices);

        var choices = setting.GetChoices(Headphones);

        Assert.Equal([string.Empty, Headphones, Speakers], choices.Select(choice => choice.Value));
        Assert.Equal(["Windows default", "Headphones (USB)", "Speakers (Realtek)"], choices.Select(choice => choice.DisplayName));
    }

    [Fact]
    public void Choices_ChosenDeviceNotConnected_ListedWithItsName()
    {
        var setting = Create([Devices[1]], id => id == Headphones ? "Headphones (USB)" : null);

        var choices = setting.GetChoices(Headphones);

        Assert.Equal(SettingChoice.Of(Headphones, "Headphones (USB) (not connected)"), choices[^1]);
        Assert.Equal(3, choices.Count);
    }

    [Fact]
    public void Choices_UnknownDevice_ListedAsUnknown()
    {
        var choices = Create([]).GetChoices("{gone}");

        Assert.Equal(SettingChoice.Of("{gone}", "Unknown device (not connected)"), choices[^1]);
    }

    [Fact]
    public void Choices_NoDevices_OnlyDefault()
    {
        Assert.Equal([SettingChoice.Of(string.Empty, "Windows default")], Create([]).GetChoices(string.Empty));
    }

    [Fact]
    public void RealDevices_ListedWithoutError()
    {
        var choices = OutputDeviceSetting.Instance.GetChoices(string.Empty);

        Assert.Equal(string.Empty, choices[0].Value);
        Assert.All(choices.Skip(1), choice => Assert.False(string.IsNullOrWhiteSpace((string)choice.Value)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{0.0.0.00000000}.{6b2f2f3c-1d1e-4c1f-9d1b-0e6a3b1d2c4f}")]
    public void Validate_DeviceIdsValid(string value)
    {
        Assert.True(OutputDeviceSetting.Instance.Validate(value).IsValid);
    }

    [Fact]
    public void Validate_TooLongOrControlCharacters_Invalid()
    {
        Assert.False(OutputDeviceSetting.Instance.Validate(new string('x', DynamicChoiceSetting.MaxLength + 1)).IsValid);
        Assert.False(OutputDeviceSetting.Instance.Validate("a\nb").IsValid);
    }

    [Fact]
    public void Json_RoundTrip()
    {
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            OutputDeviceSetting.Instance.WriteJson(writer, Headphones);
        }

        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(buffer.ToArray()));
        Assert.True(OutputDeviceSetting.Instance.TryReadJson(document.RootElement, out var value));
        Assert.Equal(Headphones, value);

        using var number = JsonDocument.Parse("5");
        Assert.False(OutputDeviceSetting.Instance.TryReadJson(number.RootElement, out _));
    }

    private static OutputDeviceSetting Create(IReadOnlyList<AudioDeviceInfo> devices, Func<string, string?>? getName = null) =>
        new(() => devices, getName ?? (_ => null));
}
