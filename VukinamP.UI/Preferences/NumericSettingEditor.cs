namespace VukinamP.UI.Preferences;

/// <summary>
/// Polje za broj sa strelicama i oznakom jedinice desno od njega; osnova za cele brojeve i trajanja.
/// Pamti tačnu vrednost, pa vrednost koja nije ceo broj jedinica (npr. ručno upisana u fajl) ostaje ista dok je
/// korisnik ne promeni.
/// </summary>
public abstract class NumericSettingEditor : ISettingEditor
{
    private const int NumberWidth = 80;

    private readonly FlowLayoutPanel _panel;
    private readonly NumericUpDown _number;
    private readonly Label _unit;
    private object _value;
    private bool _isUpdating;

    protected NumericSettingEditor(decimal minimum, decimal maximum, decimal increment, int decimalPlaces, object initialValue)
    {
        ArgumentNullException.ThrowIfNull(initialValue);

        _number = new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Increment = increment,
            DecimalPlaces = decimalPlaces,
            Width = NumberWidth,
            TextAlign = HorizontalAlignment.Right,
        };
        _unit = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(4, 0, 0, 0) };
        _panel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        _panel.Controls.AddRange([_number, _unit]);

        _value = initialValue;
        _number.ValueChanged += OnNumberChanged;
    }

    public event EventHandler? ValueChanged;

    public Control Control => _panel;

    public bool ShowsName => false;

    /// <summary>Polje za broj, za oznaku i testove.</summary>
    public NumericUpDown NumberBox => _number;

    /// <summary>Tekst desno od polja (jedinica i pomoćni opis).</summary>
    public string UnitText => _unit.Text;

    public object Value
    {
        get => _value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _value = value;
            _isUpdating = true;
            try
            {
                _number.Value = Math.Clamp(ToNumber(value), _number.Minimum, _number.Maximum);
            }
            finally
            {
                _isUpdating = false;
            }

            UpdateUnitText();
        }
    }

    public bool Enabled
    {
        get => _panel.Enabled;
        set => _panel.Enabled = value;
    }

    // Čitanje vrednosti polja prihvata upisan tekst (NumericUpDown ga tada proverava i diže ValueChanged).
    public void Commit() => _ = _number.Value;

    /// <summary>Vrednost podešavanja kao broj u polju.</summary>
    protected abstract decimal ToNumber(object value);

    /// <summary>Broj iz polja kao vrednost podešavanja.</summary>
    protected abstract object FromNumber(decimal number);

    /// <summary>Tekst desno od polja za trenutnu vrednost (jedinica, npr. "min (1 h 30 min)").</summary>
    protected abstract string GetUnitText(object value);

    /// <summary>Izvedena klasa ovo zove na kraju konstruktora, kad su joj pravila postavljena.</summary>
    protected void Initialize() => Value = _value;

    private void OnNumberChanged(object? sender, EventArgs e)
    {
        if (_isUpdating)
        {
            return;
        }

        _value = FromNumber(_number.Value);
        UpdateUnitText();
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Panel zatvara i polje i oznaku.
            _panel.Dispose();
        }
    }

    private void UpdateUnitText()
    {
        _unit.Text = GetUnitText(_value);
        _unit.Visible = _unit.Text.Length > 0;
    }
}
