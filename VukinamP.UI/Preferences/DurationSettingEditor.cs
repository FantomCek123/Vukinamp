using System.Globalization;
using System.Text;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Trajanje kao ceo broj jedinica (<see cref="DurationUnit.Choose"/>), npr. tranzicija u minutima. Kad vrednost pređe
/// sledeću veću jedinicu, desno se ispiše i čitljivo (npr. "min (1 h 30 min)").
/// </summary>
public sealed class DurationSettingEditor : NumericSettingEditor
{
    private static readonly CompositeFormat HintFormat = CompositeFormat.Parse("{0} ({1})");

    private readonly DurationUnit _unit;

    public DurationSettingEditor(IDurationSetting setting)
        : this(setting, DurationUnit.Choose(setting ?? throw new ArgumentNullException(nameof(setting))))
    {
    }

    private DurationSettingEditor(IDurationSetting setting, DurationUnit unit)
        : base(
            unit.ToUnits(setting.Min),
            unit.ToUnits(setting.Max),
            Math.Max(1, decimal.Round(unit.ToUnits(setting.Increment))),
            decimalPlaces: 0,
            setting.DefaultValue)
    {
        _unit = unit;
        Initialize();
    }

    /// <summary>Jedinica u kojoj se unosi.</summary>
    public DurationUnit Unit => _unit;

    protected override decimal ToNumber(object value) => value is TimeSpan duration ? _unit.ToUnits(duration) : 0;

    protected override object FromNumber(decimal number) => _unit.FromUnits(number);

    protected override string GetUnitText(object value)
    {
        // Čitljiv oblik samo kad dodaje nešto: vrednost od bar jedne veće jedinice (90 min = 1 h 30 min).
        var index = DurationUnit.All.ToList().IndexOf(_unit);
        var isAboveLargerUnit = index > 0 && value is TimeSpan duration && duration >= DurationUnit.All[index - 1].Size;

        return isAboveLargerUnit
            ? string.Format(CultureInfo.CurrentCulture, HintFormat, _unit.Symbol, DurationText.Format((TimeSpan)value, CultureInfo.CurrentCulture))
            : _unit.Symbol;
    }
}
