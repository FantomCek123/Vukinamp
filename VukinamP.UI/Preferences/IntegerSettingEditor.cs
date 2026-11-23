using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>Ceo broj u opsegu podešavanja, sa korakom i jedinicom (<see cref="SettingValueKind.WholeNumber"/>).</summary>
public sealed class IntegerSettingEditor : NumericSettingEditor
{
    private readonly string _unit;

    public IntegerSettingEditor(IIntegerSetting setting)
        : base(
            (setting ?? throw new ArgumentNullException(nameof(setting))).Min,
            setting.Max,
            setting.Increment,
            decimalPlaces: 0,
            setting.DefaultValue)
    {
        _unit = setting.Unit ?? string.Empty;
        Initialize();
    }

    protected override decimal ToNumber(object value) => value is int number ? number : 0;

    protected override object FromNumber(decimal number) => (int)decimal.Round(number);

    protected override string GetUnitText(object value) => _unit;
}
