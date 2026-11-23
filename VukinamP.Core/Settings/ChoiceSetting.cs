using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>Izbor jedne od ponuđenih vrednosti enumeracije; u JSON-u se piše kao ime vrednosti.</summary>
public abstract class ChoiceSetting<T> : SettingDefinition<T>, IChoiceSetting
    where T : struct, Enum
{
    protected ChoiceSetting(
        string key,
        SettingGroup group,
        string displayName,
        T defaultValue,
        IEnumerable<SettingChoice> choices,
        string? description = null,
        int order = 0)
        : base(key, group, displayName, SettingValueKind.Choice, defaultValue, description, order)
    {
        ArgumentNullException.ThrowIfNull(choices);

        var list = choices.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Izbor mora imati bar jednu ponuđenu vrednost.", nameof(choices));
        }

        var seen = new HashSet<T>();
        foreach (var choice in list)
        {
            if (choice.Value is not T typed)
            {
                throw new ArgumentException($"Ponuđena vrednost mora biti tipa {typeof(T).Name}.", nameof(choices));
            }

            if (!seen.Add(typed))
            {
                throw new ArgumentException($"Vrednost '{typed}' je ponuđena više puta.", nameof(choices));
            }
        }

        Choices = list;
        EnsureDefaultIsValid();
    }

    public IReadOnlyList<SettingChoice> Choices { get; }

    public override SettingValidation Validate(T value) =>
        Choices.Any(choice => value.Equals(choice.Value))
            ? SettingValidation.Valid
            : SettingValidation.Invalid("The value is not one of the offered choices.");

    public override bool TryReadJson(JsonElement element, out T value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.String
            && Enum.TryParse(element.GetString(), ignoreCase: true, out value);
    }

    public override void WriteJson(Utf8JsonWriter writer, T value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString());
    }
}
