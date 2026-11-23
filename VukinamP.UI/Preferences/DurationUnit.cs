using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Jedinica u kojoj dijalog prikazuje i unosi trajanje (sati, minuti, sekunde, milisekunde). Bira se najveća jedinica
/// u kojoj su granice, korak i podrazumevana vrednost celi brojevi, pa se unosi ceo broj (npr. tranzicija u minutima,
/// crossfade u sekundama).
/// </summary>
public sealed record DurationUnit(string Symbol, TimeSpan Size)
{
    public static DurationUnit Hours { get; } = new("h", TimeSpan.FromHours(1));

    public static DurationUnit Minutes { get; } = new("min", TimeSpan.FromMinutes(1));

    public static DurationUnit Seconds { get; } = new("s", TimeSpan.FromSeconds(1));

    public static DurationUnit Milliseconds { get; } = new("ms", TimeSpan.FromMilliseconds(1));

    /// <summary>Od najveće ka najmanjoj.</summary>
    public static IReadOnlyList<DurationUnit> All { get; } = [Hours, Minutes, Seconds, Milliseconds];

    /// <summary>Najveća jedinica koja deli granice, korak i podrazumevanu vrednost; inače milisekunde.</summary>
    public static DurationUnit Choose(IDurationSetting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);

        var defaultValue = setting.DefaultValue is TimeSpan value ? value : setting.Min;
        return All.FirstOrDefault(unit =>
                unit.Divides(setting.Min) && unit.Divides(setting.Max) && unit.Divides(setting.Increment) && unit.Divides(defaultValue))
            ?? Milliseconds;
    }

    /// <summary>Trajanje izraženo u ovoj jedinici (može imati decimale kad nije deljivo).</summary>
    public decimal ToUnits(TimeSpan value) => (decimal)value.Ticks / Size.Ticks;

    /// <summary>Trajanje od broja jedinica; zaokružuje na tik.</summary>
    public TimeSpan FromUnits(decimal units) => TimeSpan.FromTicks((long)Math.Round(units * Size.Ticks));

    public bool Divides(TimeSpan value) => value.Ticks % Size.Ticks == 0;
}
