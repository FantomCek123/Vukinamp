using VukinamP.Audio.Output;
using VukinamP.Core.Settings;

namespace VukinamP.Audio.Settings;

/// <summary>
/// Izlazni audio uređaj: Id uređaja, a prazno je podrazumevani Windows uređaj. Ponuđeni su uređaji koji su sada
/// priključeni; izabran uređaj koji nije priključen ostaje izabran (sa oznakom), pa se zvuk vraća na njega kad se
/// pojavi (vidi <see cref="AudioOutputManager"/>).
/// </summary>
public sealed class OutputDeviceSetting : DynamicChoiceSetting
{
    public const string DefaultDeviceDisplayName = "Windows default";
    public const string NotConnectedSuffix = " (not connected)";
    public const string UnknownDeviceName = "Unknown device";

    private const int DisplayOrder = 60;

    private readonly Func<IReadOnlyList<AudioDeviceInfo>> _listDevices;
    private readonly Func<string, string?> _getDeviceName;

    /// <param name="listDevices">Priključeni uređaji (testovi daju svoje).</param>
    /// <param name="getDeviceName">Naziv poznatog uređaja koji nije priključen; null kad ga Windows ne zna.</param>
    public OutputDeviceSetting(Func<IReadOnlyList<AudioDeviceInfo>> listDevices, Func<string, string?> getDeviceName)
        : base(
            key: "sound.outputDevice",
            group: SettingGroups.Sound,
            displayName: "Output device",
            defaultValue: string.Empty,
            description: "Where the sound goes. If the chosen device is unplugged, VukinamP switches to the Windows "
                + "default device and returns to the chosen one when it is plugged in again.",
            order: DisplayOrder)
    {
        ArgumentNullException.ThrowIfNull(listDevices);
        ArgumentNullException.ThrowIfNull(getDeviceName);

        _listDevices = listDevices;
        _getDeviceName = getDeviceName;
    }

    /// <summary>Podešavanje nad pravim uređajima Windowsa.</summary>
    public static OutputDeviceSetting Instance { get; } = new(AudioDevices.GetOutputDevices, AudioDevices.TryGetName);

    public override IReadOnlyList<SettingChoice> GetChoices(string currentValue)
    {
        ArgumentNullException.ThrowIfNull(currentValue);

        var choices = new List<SettingChoice> { SettingChoice.Of(string.Empty, DefaultDeviceDisplayName) };
        var isListed = currentValue.Length == 0;
        foreach (var device in _listDevices())
        {
            choices.Add(SettingChoice.Of(device.Id, device.Name));
            isListed |= string.Equals(device.Id, currentValue, StringComparison.OrdinalIgnoreCase);
        }

        if (!isListed)
        {
            var name = _getDeviceName(currentValue) ?? UnknownDeviceName;
            choices.Add(SettingChoice.Of(currentValue, name + NotConnectedSuffix));
        }

        return choices;
    }
}
