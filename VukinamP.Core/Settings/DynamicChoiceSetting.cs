using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>
/// Izbor iz spiska koji se zna tek dok program radi (npr. audio uređaji). Vrednost je tekst (Id ponuđene vrednosti) i
/// u JSON-u se piše kao string. Provera ne traži da vrednost bude među trenutno ponuđenima: izabran uređaj koji nije
/// priključen ostaje izabran, pa se program vraća na njega kad se pojavi.
/// </summary>
public abstract class DynamicChoiceSetting : SettingDefinition<string>, IDynamicChoiceSetting
{
    /// <summary>Najduža vrednost; Id-jevi uređaja su kraći od 100 znakova.</summary>
    public const int MaxLength = 512;

    protected DynamicChoiceSetting(
        string key,
        SettingGroup group,
        string displayName,
        string defaultValue,
        string? description = null,
        int order = 0)
        : base(key, group, displayName, SettingValueKind.DynamicChoice, defaultValue, description, order)
    {
        EnsureDefaultIsValid();
    }

    public abstract IReadOnlyList<SettingChoice> GetChoices(string currentValue);

    public override SettingValidation Validate(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > MaxLength)
        {
            return SettingValidation.Invalid("The value is too long.");
        }

        return value.Any(char.IsControl)
            ? SettingValidation.Invalid("The value contains invalid characters.")
            : SettingValidation.Valid;
    }

    public override bool TryReadJson(JsonElement element, out string value)
    {
        value = element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : string.Empty;
        return element.ValueKind == JsonValueKind.String;
    }

    public override void WriteJson(Utf8JsonWriter writer, string value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value);
    }
}
