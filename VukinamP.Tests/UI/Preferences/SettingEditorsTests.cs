using System.Globalization;
using System.Text.Json;
using System.Windows.Forms;
using VukinamP.Audio.Settings;
using VukinamP.Sources.Settings;
using VukinamP.Core.Settings;
using VukinamP.Playback.Settings;
using VukinamP.Playback.TrackTransitions;
using VukinamP.UI.Preferences;
using VukinamP.UI.Settings;

namespace VukinamP.Tests.UI.Preferences;

public sealed class SettingEditorsTests
{
    public static TheoryData<string> AllKeys()
    {
        var data = new TheoryData<string>();
        foreach (var definition in AllDefinitions())
        {
            data.Add(definition.Key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void EverySetting_GetsARealEditor_ThatShowsItsValue(string key)
    {
        var definition = AllDefinitions().Single(d => d.Key == key);

        using var editor = SettingEditors.Create(definition);

        Assert.IsNotType<ReadOnlySettingEditor>(editor);
        Assert.Equal(definition.DefaultValue, editor.Value);
    }

    [Fact]
    public void SettingValueFromCode_DoesNotRaiseValueChanged()
    {
        using var editor = SettingEditors.Create(AntiRepeatCountSetting.Instance);
        var raised = 0;
        editor.ValueChanged += (_, _) => raised++;

        editor.Value = 42;

        Assert.Equal(42, editor.Value);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void Integer_UsesRangeAndUnit()
    {
        using var editor = Assert.IsType<IntegerSettingEditor>(SettingEditors.Create(NormalizationTargetSetting.Instance));

        Assert.Equal(NormalizationTargetSetting.Instance.Min, editor.NumberBox.Minimum);
        Assert.Equal(NormalizationTargetSetting.Instance.Max, editor.NumberBox.Maximum);
        Assert.Equal("LUFS", editor.UnitText);
    }

    [Fact]
    public void Integer_UserChange_RaisesValueChanged()
    {
        using var editor = Assert.IsType<IntegerSettingEditor>(SettingEditors.Create(AntiRepeatCountSetting.Instance));
        object? reported = null;
        editor.ValueChanged += (_, _) => reported = editor.Value;

        editor.NumberBox.Value = 25;

        Assert.Equal(25, reported);
    }

    [Fact]
    public void Duration_TransitionLength_IsEditedInMinutes_WithReadableHint()
    {
        using var editor = Assert.IsType<DurationSettingEditor>(SettingEditors.Create(TransitionDurationSetting.Instance));
        object? reported = null;
        editor.ValueChanged += (_, _) => reported = editor.Value;

        Assert.Equal(DurationUnit.Minutes, editor.Unit);
        Assert.Equal(1m, editor.NumberBox.Minimum);
        Assert.Equal(1440m, editor.NumberBox.Maximum);

        editor.NumberBox.Value = 90;

        Assert.Equal(TimeSpan.FromMinutes(90), reported);
        Assert.Equal("min (" + DurationText.Format(TimeSpan.FromMinutes(90), CultureInfo.CurrentCulture) + ")", editor.UnitText);
    }

    [Fact]
    public void Duration_ShortValue_ShowsOnlyUnit()
    {
        using var editor = Assert.IsType<DurationSettingEditor>(SettingEditors.Create(TransitionDurationSetting.Instance));

        editor.Value = TimeSpan.FromMinutes(45);

        Assert.Equal("min", editor.UnitText);
        Assert.Equal(45m, editor.NumberBox.Value);
    }

    [Fact]
    public void Duration_ValueBetweenUnits_StaysExact_UntilUserChangesIt()
    {
        using var editor = Assert.IsType<DurationSettingEditor>(SettingEditors.Create(SessionSaveIntervalSetting.Instance));
        var exact = TimeSpan.FromSeconds(30.5);

        editor.Value = exact;

        Assert.Equal(exact, editor.Value);
    }

    [Fact]
    public void Numeric_Commit_AcceptsTypedText()
    {
        using var editor = Assert.IsType<IntegerSettingEditor>(SettingEditors.Create(AntiRepeatCountSetting.Instance));
        object? reported = null;
        editor.ValueChanged += (_, _) => reported = editor.Value;

        editor.NumberBox.Text = "7";
        editor.Commit();

        Assert.Equal(7, reported);
    }

    [Fact]
    public void Choice_ListsChoices_AndReportsSelection()
    {
        using var editor = Assert.IsType<ChoiceSettingEditor>(SettingEditors.Create(TrackTransitionModeSetting.Instance));
        object? reported = null;
        editor.ValueChanged += (_, _) => reported = editor.Value;

        Assert.Equal(0, editor.SelectedIndex);
        editor.Select(1);

        Assert.Equal(TrackTransitionMode.Gapless, reported);

        editor.Value = TrackTransitionMode.Crossfade;
        Assert.Equal(0, editor.SelectedIndex);
    }

    [Fact]
    public void Boolean_ShowsName_AndReportsClick()
    {
        using var editor = Assert.IsType<BooleanSettingEditor>(SettingEditors.Create(ShowQueueSetting.Instance));
        object? reported = null;
        editor.ValueChanged += (_, _) => reported = editor.Value;

        Assert.True(editor.ShowsName);
        Assert.Equal(ShowQueueSetting.Instance.DisplayName, editor.Control.Text);
        ((CheckBox)editor.Control).Checked = true;

        Assert.Equal(true, reported);
    }

    [Fact]
    public void UnknownKind_IsShownReadOnly()
    {
        using var editor = SettingEditors.Create(new TextSetting());

        var readOnly = Assert.IsType<ReadOnlySettingEditor>(editor);
        Assert.Equal("hello", readOnly.Control.Text);
    }

    private static IEnumerable<ISettingDefinition> AllDefinitions() => PlaybackSettings.All.Concat(AudioSettings.All).Concat(YouTubeSettings.All).Concat(SearchSettings.All).Concat(UiSettings.All);

    // Vrsta za koju dijalog nema editor.
    private sealed class TextSetting : SettingDefinition<string>
    {
        public TextSetting()
            : base("test.text", SettingGroups.Other, "Text", (SettingValueKind)99, "hello", description: null, order: 0)
        {
        }

        public override SettingValidation Validate(string value) => SettingValidation.Valid;

        public override bool TryReadJson(JsonElement element, out string value)
        {
            value = element.GetString() ?? string.Empty;
            return true;
        }

        public override void WriteJson(Utf8JsonWriter writer, string value) => writer.WriteStringValue(value);
    }
}
