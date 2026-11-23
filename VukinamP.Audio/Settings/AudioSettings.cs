using VukinamP.Core.Settings;

namespace VukinamP.Audio.Settings;

/// <summary>Podešavanja audio izlaza; composition root ih dodaje u katalog.</summary>
public static class AudioSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        OutputDeviceSetting.Instance,
    ];

    /// <summary>Izabrani izlazni uređaj; null je podrazumevani Windows uređaj.</summary>
    public static string? GetOutputDeviceId(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var deviceId = settings.GetValue(OutputDeviceSetting.Instance);
        return deviceId.Length == 0 ? null : deviceId;
    }
}
