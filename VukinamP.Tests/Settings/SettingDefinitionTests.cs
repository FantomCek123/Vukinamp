using VukinamP.Core.Settings;
using static VukinamP.Tests.Settings.TestSettings;

namespace VukinamP.Tests.Settings;

public sealed class SettingDefinitionTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("transition.duration")]
    [InlineData("shuffle.antiRepeatCount")]
    [InlineData("a1.bC2")]
    public void Key_Valid_IsAccepted(string key)
    {
        var definition = new KeyedFlag(key);

        Assert.Equal(key, definition.Key);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("1a")]
    [InlineData("a..b")]
    [InlineData(".a")]
    [InlineData("a.")]
    [InlineData("a b")]
    [InlineData("a.1b")]
    [InlineData("a-b")]
    [InlineData("čas")]
    public void Key_Invalid_Throws(string key)
    {
        Assert.ThrowsAny<ArgumentException>(() => new KeyedFlag(key));
    }

    [Fact]
    public void IsEnabled_ByDefault_IsTrueWithoutReadingOtherSettings()
    {
        Assert.True(Flag.IsEnabled(_ => throw new InvalidOperationException("Ne sme da čita druga podešavanja.")));
        Assert.Throws<ArgumentNullException>(() => Flag.IsEnabled(null!));
    }

    [Fact]
    public void Constructor_DefaultOutOfRange_Throws()
    {
        Assert.Throws<ArgumentException>(() => new BadDefaultCount());
    }

    [Fact]
    public void Metadata_IsExposed()
    {
        Assert.Equal(SettingValueKind.Boolean, Flag.Kind);
        Assert.Equal(SettingValueKind.WholeNumber, Count.Kind);
        Assert.Equal(SettingValueKind.Duration, Delay.Kind);
        Assert.Equal(SettingValueKind.Choice, Mode.Kind);
        Assert.Equal(typeof(int), ((ISettingDefinition)Count).ValueType);
        Assert.Equal(TestCount.DefaultCount, ((ISettingDefinition)Count).DefaultValue);
        Assert.Same(SettingGroups.Other, Count.Group);
    }

    [Fact]
    public void Boolean_ReadAndWrite()
    {
        Assert.True(Flag.TryReadJson(JsonHelper.Parse("true"), out var on) && on);
        Assert.True(Flag.TryReadJson(JsonHelper.Parse("false"), out var off) && !off);
        Assert.False(Flag.TryReadJson(JsonHelper.Parse("1"), out _));
        Assert.False(Flag.TryReadJson(JsonHelper.Parse("\"true\""), out _));
        Assert.Equal("true", JsonHelper.Write(Flag, true));
        Assert.True(Flag.Validate(true).IsValid);
    }

    [Theory]
    [InlineData(TestCount.Minimum, true)]
    [InlineData(TestCount.Maximum, true)]
    [InlineData(7, true)]
    [InlineData(TestCount.Minimum - 1, false)]
    [InlineData(TestCount.Maximum + 1, false)]
    public void Integer_Validate_ChecksRange(int value, bool expectedValid)
    {
        var validation = Count.Validate(value);

        Assert.Equal(expectedValid, validation.IsValid);
        Assert.Equal(!expectedValid, validation.Error is not null);
    }

    [Fact]
    public void Integer_ReadJson_AcceptsOnlyWholeNumbers()
    {
        Assert.True(Count.TryReadJson(JsonHelper.Parse("7"), out var value));
        Assert.Equal(7, value);

        Assert.False(Count.TryReadJson(JsonHelper.Parse("7.5"), out _));
        Assert.False(Count.TryReadJson(JsonHelper.Parse("\"7\""), out _));
        Assert.False(Count.TryReadJson(JsonHelper.Parse("99999999999"), out _));
        Assert.False(Count.TryReadJson(JsonHelper.Parse("null"), out _));
    }

    [Fact]
    public void Integer_ReadJson_DoesNotCheckRange()
    {
        Assert.True(Count.TryReadJson(JsonHelper.Parse("99"), out var value));
        Assert.False(Count.Validate(value).IsValid);
    }

    [Fact]
    public void Integer_Write_IsPlainNumber()
    {
        Assert.Equal("7", JsonHelper.Write(Count, 7));
    }

    [Theory]
    [InlineData("90", 90.0)]
    [InlineData("0.5", 0.5)]
    [InlineData("300", 300.0)]
    public void Duration_ReadJson_ReadsSeconds(string json, double seconds)
    {
        Assert.True(Delay.TryReadJson(JsonHelper.Parse(json), out var value));
        Assert.Equal(TimeSpan.FromSeconds(seconds), value);
    }

    [Theory]
    [InlineData("\"90\"")]
    [InlineData("true")]
    [InlineData("1e300")]
    [InlineData("null")]
    public void Duration_ReadJson_RejectsOtherShapes(string json)
    {
        Assert.False(Delay.TryReadJson(JsonHelper.Parse(json), out _));
    }

    [Fact]
    public void Duration_WriteThenRead_RoundTrips()
    {
        var original = TimeSpan.FromSeconds(95.5);

        var json = JsonHelper.Write(Delay, original);

        Assert.True(Delay.TryReadJson(JsonHelper.Parse(json), out var read));
        Assert.Equal(original, read);
    }

    [Fact]
    public void Duration_Validate_ChecksRange()
    {
        Assert.True(Delay.Validate(TestDelay.Minimum).IsValid);
        Assert.True(Delay.Validate(TestDelay.Maximum).IsValid);
        Assert.False(Delay.Validate(TestDelay.Minimum - TimeSpan.FromTicks(1)).IsValid);
        Assert.False(Delay.Validate(TestDelay.Maximum + TimeSpan.FromTicks(1)).IsValid);
    }

    [Fact]
    public void Choice_Validate_OnlyOfferedValuesAreValid()
    {
        Assert.True(Mode.Validate(TestMode.Alpha).IsValid);
        Assert.True(Mode.Validate(TestMode.Beta).IsValid);
        Assert.False(Mode.Validate(TestMode.Gamma).IsValid);
    }

    [Theory]
    [InlineData("\"Beta\"", TestMode.Beta)]
    [InlineData("\"beta\"", TestMode.Beta)]
    [InlineData("\"Gamma\"", TestMode.Gamma)]
    public void Choice_ReadJson_ReadsNameIgnoringCase(string json, TestMode expected)
    {
        Assert.True(Mode.TryReadJson(JsonHelper.Parse(json), out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("\"Delta\"")]
    [InlineData("1")]
    [InlineData("null")]
    public void Choice_ReadJson_RejectsUnknownNameAndOtherShapes(string json)
    {
        Assert.False(Mode.TryReadJson(JsonHelper.Parse(json), out _));
    }

    [Fact]
    public void Choice_Write_IsEnumName()
    {
        Assert.Equal("\"Beta\"", JsonHelper.Write(Mode, TestMode.Beta));
    }

    [Fact]
    public void Choice_ExposesChoicesInOrder()
    {
        var choices = Mode.Choices;

        Assert.Equal(["Alfa", "Beta"], choices.Select(c => c.DisplayName));
        Assert.Equal([(object)TestMode.Alpha, TestMode.Beta], choices.Select(c => c.Value));
    }

    [Fact]
    public void Choice_Constructor_RejectsBadChoices()
    {
        Assert.Throws<ArgumentException>(() => new BadChoices([]));
        Assert.Throws<ArgumentException>(() => new BadChoices(
            [SettingChoice.Of(TestMode.Alpha, "A"), SettingChoice.Of(TestMode.Alpha, "B")]));
        Assert.Throws<ArgumentException>(() => new BadChoices([SettingChoice.Of(1, "Broj")]));
        Assert.Throws<ArgumentException>(() => new BadChoices(
            [SettingChoice.Of(TestMode.Beta, "B")],
            defaultValue: TestMode.Alpha));
    }

    [Fact]
    public void NonGeneric_ValidateValue_WrongTypeIsInvalid()
    {
        ISettingDefinition definition = Count;

        Assert.True(definition.ValidateValue(5).IsValid);
        Assert.False(definition.ValidateValue("5").IsValid);
        Assert.False(definition.ValidateValue(null).IsValid);
        Assert.False(definition.ValidateValue(50).IsValid);
    }

    [Fact]
    public void NonGeneric_TryReadJson_ReturnsBoxedValue()
    {
        ISettingDefinition definition = Count;

        Assert.True(definition.TryReadJson(JsonHelper.Parse("4"), out var value));
        Assert.Equal(4, value);
        Assert.False(definition.TryReadJson(JsonHelper.Parse("\"x\""), out var none));
        Assert.Null(none);
    }

    [Fact]
    public void NonGeneric_WriteJson_WrongTypeThrows()
    {
        ISettingDefinition definition = Count;

        Assert.Throws<ArgumentException>(() => JsonHelper.Write(definition, "sedam"));
    }

    [Fact]
    public void SettingValidation_DefaultIsValid()
    {
        Assert.True(default(SettingValidation).IsValid);
        Assert.True(SettingValidation.Valid.IsValid);
        Assert.False(SettingValidation.Invalid("greška").IsValid);
        Assert.Throws<ArgumentException>(() => SettingValidation.Invalid(" "));
    }
}
