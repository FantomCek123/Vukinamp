using System.Globalization;
using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>
/// Zajednička osnova definicija: ključ, grupa, nazivi i podrazumevana vrednost. Konkretne vrste
/// (<see cref="IntegerSetting"/>, <see cref="DurationSetting"/>...) dodaju pravila provere i JSON oblik.
/// </summary>
public abstract class SettingDefinition<T> : ISettingDefinition<T>
    where T : notnull
{
    private const char KeySeparator = '.';

    protected SettingDefinition(
        string key,
        SettingGroup group,
        string displayName,
        SettingValueKind kind,
        T defaultValue,
        string? description,
        int order)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(defaultValue);
        ValidateKey(key);

        Key = key;
        Group = group;
        DisplayName = displayName;
        Kind = kind;
        DefaultValue = defaultValue;
        Description = description;
        Order = order;
    }

    public string Key { get; }

    public SettingGroup Group { get; }

    public string DisplayName { get; }

    public string? Description { get; }

    public int Order { get; }

    public SettingValueKind Kind { get; }

    public Type ValueType => typeof(T);

    public T DefaultValue { get; }

    object ISettingDefinition.DefaultValue => DefaultValue;

    public abstract SettingValidation Validate(T value);

    /// <summary>Podrazumevano uvek ima uticaja; podešavanje koje zavisi od drugog ovo menja.</summary>
    public virtual bool IsEnabled(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return true;
    }

    public abstract bool TryReadJson(JsonElement element, out T value);

    public abstract void WriteJson(Utf8JsonWriter writer, T value);

    SettingValidation ISettingDefinition.ValidateValue(object? value) =>
        value is T typed
            ? Validate(typed)
            : SettingValidation.Invalid(
                string.Create(CultureInfo.InvariantCulture, $"The value must be of type {typeof(T).Name}."));

    bool ISettingDefinition.TryReadJson(JsonElement element, out object? value)
    {
        if (TryReadJson(element, out var typed))
        {
            value = typed;
            return true;
        }

        value = null;
        return false;
    }

    void ISettingDefinition.WriteJson(Utf8JsonWriter writer, object value)
    {
        ArgumentNullException.ThrowIfNull(writer);

        if (value is not T typed)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Vrednost podešavanja '{Key}' mora biti tipa {typeof(T).Name}."),
                nameof(value));
        }

        WriteJson(writer, typed);
    }

    /// <summary>Konkretna vrsta poziva ovo na kraju konstruktora, kad su joj pravila (opseg, izbori) postavljena.</summary>
    protected void EnsureDefaultIsValid()
    {
        var validation = Validate(DefaultValue);
        if (!validation.IsValid)
        {
            throw new ArgumentException(
                $"Podrazumevana vrednost podešavanja '{Key}' nije ispravna: {validation.Error}",
                nameof(DefaultValue));
        }
    }

    // Segmenti od slova i cifara, prvi znak segmenta je malo slovo; odvojeni tačkom.
    private static void ValidateKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var segmentStart = true;
        foreach (var character in key)
        {
            if (character == KeySeparator)
            {
                if (segmentStart)
                {
                    throw InvalidKey(key);
                }

                segmentStart = true;
                continue;
            }

            var isLowerLetter = character is >= 'a' and <= 'z';
            var isInnerCharacter = character is (>= 'A' and <= 'Z') or (>= '0' and <= '9');
            if (!isLowerLetter && (segmentStart || !isInnerCharacter))
            {
                throw InvalidKey(key);
            }

            segmentStart = false;
        }

        if (segmentStart)
        {
            throw InvalidKey(key);
        }
    }

    private static ArgumentException InvalidKey(string key) =>
        new($"Ključ podešavanja '{key}' nije ispravan: segmenti od slova i cifara, počinju malim slovom, odvojeni tačkom.", nameof(key));
}
