using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>Podešavanje uključeno/isključeno.</summary>
public abstract class BooleanSetting : SettingDefinition<bool>
{
    protected BooleanSetting(
        string key,
        SettingGroup group,
        string displayName,
        bool defaultValue,
        string? description = null,
        int order = 0)
        : base(key, group, displayName, SettingValueKind.Boolean, defaultValue, description, order)
    {
    }

    public override SettingValidation Validate(bool value) => SettingValidation.Valid;

    public override bool TryReadJson(JsonElement element, out bool value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.True:
                value = true;
                return true;
            case JsonValueKind.False:
                value = false;
                return true;
            default:
                value = default;
                return false;
        }
    }

    public override void WriteJson(Utf8JsonWriter writer, bool value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteBooleanValue(value);
    }
}
