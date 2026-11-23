using System.Text;
using System.Text.Json;
using VukinamP.Core.Settings;

namespace VukinamP.Tests.Settings;

internal static class JsonHelper
{
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static string Write(ISettingDefinition definition, object value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            definition.WriteJson(writer, value);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
