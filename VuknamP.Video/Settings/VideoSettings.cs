using VuknamP.Core.Settings;
using VuknamP.Video.Decoding;

namespace VuknamP.Video.Settings;

/// <summary>Podešavanja strane "Video"; composition root ih dodaje u katalog.</summary>
public static class VideoSettings
{
    public static IReadOnlyList<ISettingDefinition> All { get; } =
    [
        ShowVideoSetting.Instance,
        HardwareVideoDecodingSetting.Instance,
        AudioDelaySetting.Instance,
        AudioDelayStepSetting.Instance,
        VideoStartSizeSetting.Instance,
        VideoAspectRatioSetting.Instance,
        FullscreenControlsSetting.Instance,
        ShowTrackTitleSetting.Instance,
        TrackTitlePositionSetting.Instance,
        VideoAlwaysOnTopSetting.Instance,
    ];

    public static VideoDisplayMode GetVideoDisplayMode(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetValue(ShowVideoSetting.Instance);
    }

    public static VideoSourceOptions GetVideoSourceOptions(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new VideoSourceOptions { UseHardwareDecoding = settings.GetValue(HardwareVideoDecodingSetting.Instance) };
    }

    /// <summary>Kašnjenje zvuka (pozitivno: zvuk kasni za slikom).</summary>
    public static TimeSpan GetAudioDelay(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return TimeSpan.FromMilliseconds(settings.GetValue(AudioDelaySetting.Instance));
    }

    public static VideoAspectRatio GetVideoAspectRatio(this ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetValue(VideoAspectRatioSetting.Instance);
    }

    // Ostala video podešavanja nemaju uticaja kad se slika ne prikazuje, pa ih dijalog gasi.
    internal static bool IsVideoShown(Func<ISettingDefinition, object> valueOf)
    {
        ArgumentNullException.ThrowIfNull(valueOf);
        return valueOf(ShowVideoSetting.Instance) is not VideoDisplayMode.Never;
    }
}
