using System.Drawing;
using VukinamP.Core.Settings;
using VukinamP.Sources.Subtitles;
using VukinamP.Video.Subtitles;

namespace VukinamP.UI.Settings;

/// <summary>
/// Podešavanja strane "Subtitles" (titlovi u prozoru "Video"; zahtevi korisnika posle koraka 34, raspored po VLC-ovoj
/// strani "Subtitles / OSD").
/// </summary>
public static class SubtitleSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        ShowSubtitlesSetting.Instance,
        SubtitleLanguageSetting.Instance,
        SecondSubtitleLanguageSetting.Instance,
        SubtitleEncodingSetting.Instance,
        SubtitleFontSetting.Instance,
        SubtitleSizeSetting.Instance,
        SubtitleColorSetting.Instance,
        SubtitleOutlineSetting.Instance,
        SubtitleOutlineColorSetting.Instance,
        SubtitleShadowSetting.Instance,
        SubtitleBackgroundSetting.Instance,
        SubtitlePositionSetting.Instance,
        SubtitleDelayStepSetting.Instance,
    ];

    public static SubtitleStyle GetSubtitleStyle(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new SubtitleStyle(
            InstalledFonts.Resolve(settings.GetValue(SubtitleFontSetting.Instance)),
            settings.GetValue(SubtitleSizeSetting.Instance),
            ToColor(settings.GetValue(SubtitleColorSetting.Instance)))
        {
            Outline = settings.GetValue(SubtitleOutlineSetting.Instance),
            OutlineColor = ToColor(settings.GetValue(SubtitleOutlineColorSetting.Instance)),
            Shadow = settings.GetValue(SubtitleShadowSetting.Instance),
            Background = settings.GetValue(SubtitleBackgroundSetting.Instance),
            RaisePixels = settings.GetValue(SubtitlePositionSetting.Instance),
        };
    }

    /// <summary>Jezici za pretragu na internetu po redu želje (drugi jezik samo ako je izabran i različit).</summary>
    public static IReadOnlyList<SubtitleLanguage> GetSubtitleLanguages(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var first = settings.GetValue(SubtitleLanguageSetting.Instance);
        var second = settings.GetValue(SecondSubtitleLanguageSetting.Instance);
        return second == SubtitleLanguage.None || second == first ? [first] : [first, second];
    }

    public static SubtitleEncoding GetSubtitleEncoding(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetValue(SubtitleEncodingSetting.Instance);
    }

    /// <summary>Da li promena utiče na izgled titlova (crtanje se pravi ponovo).</summary>
    public static bool AffectsStyle(SettingsChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);

        return change.Affects(SubtitleFontSetting.Instance)
            || change.Affects(SubtitleSizeSetting.Instance)
            || change.Affects(SubtitleColorSetting.Instance)
            || change.Affects(SubtitleOutlineSetting.Instance)
            || change.Affects(SubtitleOutlineColorSetting.Instance)
            || change.Affects(SubtitleShadowSetting.Instance)
            || change.Affects(SubtitleBackgroundSetting.Instance)
            || change.Affects(SubtitlePositionSetting.Instance);
    }

    public static Color ToColor(SubtitleColor color) => color switch
    {
        SubtitleColor.Yellow => Color.FromArgb(0xFF, 0xF0, 0x3C),
        SubtitleColor.Green => Color.FromArgb(0x5C, 0xFF, 0x7A),
        SubtitleColor.Cyan => Color.FromArgb(0x64, 0xE8, 0xFF),
        SubtitleColor.LightGray => Color.FromArgb(0xD2, 0xD2, 0xD2),
        SubtitleColor.Black => Color.Black,
        SubtitleColor.DarkGray => Color.FromArgb(0x40, 0x40, 0x40),
        _ => Color.White,
    };

    // Izgled titlova nema uticaja dok su isključeni, pa ga dijalog gasi.
    internal static bool AreShown(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(ShowSubtitlesSetting.Instance) is true;
    }
}