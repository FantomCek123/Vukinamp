using System.Globalization;
using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>Podešavanje trajanja u zatvorenom opsegu [min, max]; u JSON-u se piše kao broj sekundi.</summary>
public abstract class DurationSetting : SettingDefinition<TimeSpan>, IDurationSetting
{
    private const string DisplayFormat = "c";

    protected DurationSetting(
        string key,
        SettingGroup group,
        string displayName,
        TimeSpan defaultValue,
        TimeSpan min,
        TimeSpan max,
        TimeSpan increment,
        string? description = null,
        int order = 0)
        : base(key, group, displayName, SettingValueKind.Duration, defaultValue, description, order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(min, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(increment, TimeSpan.Zero);

        Min = min;
        Max = max;
        Increment = increment;
        EnsureDefaultIsValid();
    }

    public TimeSpan Min { get; }

    public TimeSpan Max { get; }

    public TimeSpan Increment { get; }

    public override SettingValidation Validate(TimeSpan value) =>
        value >= Min && value <= Max
            ? SettingValidation.Valid
            : SettingValidation.Invalid(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The value must be between {Min.ToString(DisplayFormat, CultureInfo.InvariantCulture)} and {Max.ToString(DisplayFormat, CultureInfo.InvariantCulture)}."));

    public override bool TryReadJson(JsonElement element, out TimeSpan value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var seconds))
        {
            return false;
        }

        // Van opsega TimeSpan-a (i NaN) nije čitljivo; opseg podešavanja proverava Validate.
        if (!double.IsFinite(seconds) || Math.Abs(seconds) > TimeSpan.MaxValue.TotalSeconds)
        {
            return false;
        }

        value = TimeSpan.FromSeconds(seconds);
        return true;
    }

    public override void WriteJson(Utf8JsonWriter writer, TimeSpan value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteNumberValue(value.TotalSeconds);
    }
}
