using System.Drawing;
using Microsoft.Extensions.Time.Testing;
using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Settings;
using VuknamP.Tests.Settings;
using VuknamP.UI.Settings;
using VuknamP.UI.Skins;

namespace VuknamP.Tests.UI;

/// <summary>Font prozora i strana "Subtitles" (zahtevi korisnika posle koraka 34).</summary>
public sealed class FontAndSubtitleSettingsTests
{
    [Fact]
    public void SubtitlesPage_KeysOrderAndDefaults()
    {
        var keys = new SettingsCatalog(UiSettings.All).Definitions
            .Where(definition => definition.Group == SettingGroups.Subtitles)
            .Select(definition => definition.Key);

        Assert.Equal(["subtitles.show", "subtitles.font", "subtitles.size", "subtitles.color", "subtitles.delayStep"], keys);

        using var settings = CreateSettings();
        Assert.True(settings.Service.GetValue(ShowSubtitlesSetting.Instance));
        Assert.Equal(SubtitleStyle.Default with { FontFamily = InstalledFonts.Resolve(InstalledFonts.DefaultFamily) }, settings.Service.GetSubtitleStyle());
        Assert.Equal(100, settings.Service.GetValue(SubtitleDelayStepSetting.Instance));
        Assert.Equal(Color.White, SubtitleStyle.Default.Color);
    }

    [Fact]
    public void SubtitleLook_IsDisabledWhileSubtitlesAreOff()
    {
        object ValueOf(ISettingDefinition definition) => definition == ShowSubtitlesSetting.Instance ? false : definition.DefaultValue;

        Assert.False(SubtitleFontSetting.Instance.IsEnabled(ValueOf));
        Assert.False(SubtitleSizeSetting.Instance.IsEnabled(ValueOf));
        Assert.False(SubtitleColorSetting.Instance.IsEnabled(ValueOf));
        Assert.False(SubtitleDelayStepSetting.Instance.IsEnabled(ValueOf));
        Assert.True(SubtitleFontSetting.Instance.IsEnabled(definition => definition.DefaultValue));
    }

    [Fact]
    public void WindowFont_InWindowsGroup_DefaultSegoeUi()
    {
        Assert.Equal("windows.font", WindowFontSetting.Instance.Key);
        Assert.Equal(SettingGroups.Windows, WindowFontSetting.Instance.Group);
        Assert.Equal("Segoe UI", WindowFontSetting.Instance.DefaultValue);
        Assert.Contains(WindowFontSetting.Instance, UiSettings.All);
    }

    [Fact]
    public void FontChoices_AreInstalledFonts_PlusChosenOneThatIsMissing()
    {
        var setting = new WindowFontSetting(() => ["Arial", "Segoe UI", "Tahoma"]);

        Assert.Equal(["Arial", "Segoe UI", "Tahoma"], setting.GetChoices("tahoma").Select(choice => choice.DisplayName));
        Assert.Equal(
            ["Arial", "Segoe UI", "Tahoma", "Stari font (not installed)"],
            setting.GetChoices("Stari font").Select(choice => choice.DisplayName));
    }

    [Fact]
    public void Resolve_MissingFont_FallsBackToDefault()
    {
        Assert.Equal(InstalledFonts.DefaultFamily, InstalledFonts.Resolve("Font koji sigurno ne postoji 123"));
        Assert.Equal(InstalledFonts.DefaultFamily, InstalledFonts.Resolve(string.Empty));
        Assert.NotEmpty(InstalledFonts.Names);
    }

    [Fact]
    public void Skin_SetFontFamily_ChangesFonts_AndTellsWindows()
    {
        using var skin = new DefaultSkin();
        var installed = InstalledFonts.Names.First(name => !string.Equals(name, skin.FontFamily, StringComparison.OrdinalIgnoreCase));
        var changes = 0;
        skin.FontChanged += (_, _) => changes++;

        skin.SetFontFamily(installed);
        skin.SetFontFamily(installed);

        Assert.Equal(1, changes);
        Assert.Equal(installed, skin.FontFamily);
        using var font = skin.CreateListFont(2);
        Assert.Equal(installed, font.FontFamily.Name, ignoreCase: true);
    }

    private static SettingsScope CreateSettings() => new();

    private sealed class SettingsScope : IDisposable
    {
        public SettingsService Service { get; } = new(new SettingsCatalog(UiSettings.All), new FakeSettingsStore(), new FakeTimeProvider());

        public void Dispose() => Service.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
