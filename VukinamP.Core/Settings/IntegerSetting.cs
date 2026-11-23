using System.Globalization;
using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>Celobrojno podešavanje u zatvorenom opsegu [min, max].</summary>
public abstract class IntegerSetting : SettingDefinition<int>, IIntegerSetting
{
    protected IntegerSetting(
        string key,
        SettingGroup group,
        string displayName,
        int defaultValue,
        int min,
        int max,
        string? description = null,
        int order = 0,
        int increment = 1,
        string? unit = null)
        : base(key, group, displayName, SettingValueKind.WholeNumber, defaultValue, description, order)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        ArgumentOutOfRangeException.ThrowIfLessThan(increment, 1);

        Min = min;
        Max = max;
        Increment = increment;
        Unit = unit;
        EnsureDefaultIsValid();
    }

    public int Min { get; }

    public int Max { get; }

    public int Increment { get; }

    public string? Unit { get; }

    public override SettingValidation Validate(int value) =>
        value >= Min && value <= Max
            ? SettingValidation.Valid
            : SettingValidation.Invalid(
                string.Create(CultureInfo.InvariantCulture, $"The value must be between {Min} and {Max}."));

    public override bool TryReadJson(JsonElement element, out int value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value);
    }

    public override void WriteJson(Utf8JsonWriter writer, int value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteNumberValue(value);
    }
}
