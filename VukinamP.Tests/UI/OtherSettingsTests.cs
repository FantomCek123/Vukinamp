using System.Diagnostics;
using System.Text.Json;
using VukinamP.Core.Settings;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI;

/// <summary>Podešavanja koraka 32 (strana "Other"): prioritet procesa i šta plejer radi pri pokretanju.</summary>
public sealed class OtherSettingsTests
{
    [Fact]
    public void OtherGroup_HasPriorityThenStartupAction()
    {
        var keys = new SettingsCatalog(UiSettings.All).Definitions
            .Where(definition => definition.Group == SettingGroups.Other)
            .Select(definition => definition.Key)
            .ToArray();

        Assert.Equal(["other.processPriority", "other.startupAction"], keys);
    }

    [Fact]
    public void ProcessPriority_NormalByDefault_OffersOnlySafeLevels()
    {
        var setting = ProcessPrioritySetting.Instance;

        Assert.Equal(ProcessPriorityClass.Normal, setting.DefaultValue);
        Assert.Equal(
            [ProcessPriorityClass.Normal, ProcessPriorityClass.AboveNormal, ProcessPriorityClass.High],
            setting.Choices.Select(choice => (ProcessPriorityClass)choice.Value).ToArray());
        Assert.False(setting.Validate(ProcessPriorityClass.RealTime).IsValid);
        Assert.False(setting.Validate(ProcessPriorityClass.Idle).IsValid);
    }

    [Fact]
    public void StartupAction_NothingByDefault()
    {
        Assert.Equal(StartupAction.Nothing, StartupActionSetting.Instance.DefaultValue);
        Assert.Equal(2, StartupActionSetting.Instance.Choices.Count);
    }

    [Fact]
    public void ProcessPriority_JsonRoundTrip_ByName()
    {
        var setting = ProcessPrioritySetting.Instance;
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            setting.WriteJson(writer, ProcessPriorityClass.AboveNormal);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        Assert.Equal("AboveNormal", document.RootElement.GetString());
        Assert.True(setting.TryReadJson(document.RootElement, out var value));
        Assert.Equal(ProcessPriorityClass.AboveNormal, value);
    }
}
