using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>Definicija podešavanja sa tipiziranom vrednošću; kroz nju <see cref="ISettings.GetValue{T}"/> vraća tačan tip.</summary>
public interface ISettingDefinition<T> : ISettingDefinition
    where T : notnull
{
    new T DefaultValue { get; }

    SettingValidation Validate(T value);

    bool TryReadJson(JsonElement element, out T value);

    void WriteJson(Utf8JsonWriter writer, T value);
}
