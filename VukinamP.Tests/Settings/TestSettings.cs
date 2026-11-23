using VukinamP.Core.Settings;

namespace VukinamP.Tests.Settings;

/// <summary>Definicije za testove: po jedna svake vrste, sa poznatim opsezima.</summary>
public static class TestSettings
{
    public static readonly SettingGroup SecondGroup = new("second", "Druga", 5);

    public static TestFlag Flag { get; } = new();

    public static TestCount Count { get; } = new();

    public static TestDelay Delay { get; } = new();

    public static TestModeChoice Mode { get; } = new();

    public static SettingsCatalog CreateCatalog() => new([Flag, Count, Delay, Mode]);

    public enum TestMode
    {
        Alpha,
        Beta,
        Gamma,
    }

    public sealed class TestFlag : BooleanSetting
    {
        public TestFlag()
            : base("test.flag", SettingGroups.Other, "Zastavica", defaultValue: false, order: 4)
        {
        }
    }

    public sealed class TestCount : IntegerSetting
    {
        public const int Minimum = 0;
        public const int Maximum = 10;
        public const int DefaultCount = 5;

        public TestCount()
            : base("test.count", SettingGroups.Other, "Broj", DefaultCount, Minimum, Maximum, order: 1)
        {
        }
    }

    public sealed class TestDelay : DurationSetting
    {
        public static readonly TimeSpan Minimum = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan Maximum = TimeSpan.FromMinutes(10);
        public static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(30);

        public TestDelay()
            : base("test.delay", SettingGroups.Other, "Kašnjenje", DefaultDelay, Minimum, Maximum, TimeSpan.FromSeconds(5), order: 2)
        {
        }
    }

    // Gamma je u enumeraciji, ali nije ponuđena.
    public sealed class TestModeChoice : ChoiceSetting<TestMode>
    {
        public TestModeChoice()
            : base(
                "test.mode",
                SettingGroups.Other,
                "Režim",
                TestMode.Alpha,
                [SettingChoice.Of(TestMode.Alpha, "Alfa"), SettingChoice.Of(TestMode.Beta, "Beta")],
                order: 3)
        {
        }
    }

    /// <summary>Bool sa proizvoljnim ključem i grupom, za proveru ključeva i kataloga.</summary>
    public sealed class KeyedFlag : BooleanSetting
    {
        public KeyedFlag(string key, SettingGroup? group = null, int order = 0)
            : base(key, group ?? SettingGroups.Other, "Zastavica", defaultValue: false, order: order)
        {
        }
    }

    public sealed class BadDefaultCount : IntegerSetting
    {
        public BadDefaultCount()
            : base("test.bad", SettingGroups.Other, "Loše", defaultValue: 11, min: 0, max: 10)
        {
        }
    }

    public sealed class BadChoices : ChoiceSetting<TestMode>
    {
        public BadChoices(IEnumerable<SettingChoice> choices, TestMode defaultValue = TestMode.Alpha)
            : base("test.badChoices", SettingGroups.Other, "Loše", defaultValue, choices)
        {
        }
    }
}
