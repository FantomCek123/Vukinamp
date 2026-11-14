using System.Drawing;
using VuknamP.Core.Settings;

namespace VuknamP.UI.Settings;

/// <summary>Podešavanja strane "Subtitles" (titlovi u prozoru "Video"; zahtev korisnika posle koraka 34).</summary>
public static class SubtitleSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        ShowSubtitlesSetting.Instance,
        SubtitleFontSetting.Instance,
        SubtitleSizeSetting.Instance,
        SubtitleColorSetting.Instance,
        SubtitleDelayStepSetting.Instance,
    ];

    public static SubtitleStyle GetSubtitleStyle(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new SubtitleStyle(
            InstalledFonts.Resolve(settings.GetValue(SubtitleFontSetting.Instance)),
            settings.GetValue(SubtitleSizeSetting.Instance),
            ToColor(settings.GetValue(SubtitleColorSetting.Instance)));
    }

    public static Color ToColor(SubtitleColor color) => color switch
    {
        SubtitleColor.Yellow => Color.FromArgb(0xFF, 0xF0, 0x3C),
        SubtitleColor.Green => Color.FromArgb(0x5C, 0xFF, 0x7A),
        SubtitleColor.Cyan => Color.FromArgb(0x64, 0xE8, 0xFF),
        SubtitleColor.LightGray => Color.FromArgb(0xD2, 0xD2, 0xD2),
        _ => Color.White,
    };

    // Izgled titlova nema uticaja dok su isključeni, pa ga dijalog gasi.
    internal static bool AreShown(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(ShowSubtitlesSetting.Instance) is true;
    }
}
