using VukinamP.Core.Settings;

namespace VukinamP.Sources.Settings;

/// <summary>Najveća veličina keša skinutih YouTube pesama; kad se napuni, brišu se one koje najduže nisu puštane.</summary>
public sealed class YouTubeCacheSizeSetting : IntegerSetting
{
    public const int MinMegabytes = 100;
    public const int MaxMegabytes = 20000;
    public const int DefaultMegabytes = 500;
    public const int IncrementMegabytes = 100;
    public const long BytesPerMegabyte = 1024L * 1024;

    private YouTubeCacheSizeSetting()
        : base(
            key: "youtube.cacheSize",
            group: SettingGroups.YouTube,
            displayName: "Cache size",
            defaultValue: DefaultMegabytes,
            min: MinMegabytes,
            max: MaxMegabytes,
            description: "YouTube tracks are downloaded to a cache on disk before they play. When the cache is full, the tracks not played for the longest time are deleted.",
            order: 10,
            increment: IncrementMegabytes,
            unit: "MB")
    {
    }

    public static YouTubeCacheSizeSetting Instance { get; } = new();
}
