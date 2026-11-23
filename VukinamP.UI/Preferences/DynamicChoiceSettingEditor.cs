using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Padajući spisak čije stavke se znaju tek dok program radi (<see cref="SettingValueKind.DynamicChoice"/>, npr.
/// audio uređaji). Spisak se osvežava pri svakom otvaranju, pa se vidi uređaj priključen dok je dijalog otvoren.
/// Trenutna vrednost je uvek u spisku, i kad je nedostupna (definicija je tada označi).
/// </summary>
public sealed class DynamicChoiceSettingEditor : ISettingEditor
{
    private const int MinimumWidth = 240;

    private readonly IDynamicChoiceSetting _setting;
    private readonly ComboBox _comboBox;
    private IReadOnlyList<SettingChoice> _choices = [];
    private string _value;
    private bool _isUpdating;

    public DynamicChoiceSettingEditor(IDynamicChoiceSetting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);

        _setting = setting;
        _comboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = MinimumWidth };
        _comboBox.SelectedIndexChanged += OnSelectedIndexChanged;
        _comboBox.DropDown += (_, _) => Reload();

        _value = (string)setting.DefaultValue;
        Reload();
    }

    public event EventHandler? ValueChanged;

    public Control Control => _comboBox;

    public bool ShowsName => false;

    /// <summary>Nazivi stavki u spisku, za testove.</summary>
    public IReadOnlyList<string> Items => [.. _choices.Select(choice => choice.DisplayName)];

    /// <summary>Izabrani red u spisku, za testove.</summary>
    public int SelectedIndex => _comboBox.SelectedIndex;

    public object Value
    {
        get => _value;
        set
        {
            _value = value as string ?? throw new ArgumentException("Vrednost mora biti tekst.", nameof(value));
            Reload();
        }
    }

    public bool Enabled
    {
        get => _comboBox.Enabled;
        set => _comboBox.Enabled = value;
    }

    public void Commit()
    {
        // Vrednost se menja odmah pri izboru; nema nepotvrđenog teksta.
    }

    /// <summary>Ponovo pita definiciju za stavke (kao pri otvaranju spiska).</summary>
    public void Reload()
    {
        _choices = _setting.GetChoices(_value);
        _isUpdating = true;
        try
        {
            _comboBox.BeginUpdate();
            _comboBox.Items.Clear();
            _comboBox.Items.AddRange([.. _choices.Select(choice => (object)choice.DisplayName)]);
            _comboBox.SelectedIndex = IndexOf(_value);
        }
        finally
        {
            _comboBox.EndUpdate();
            _isUpdating = false;
        }
    }

    /// <summary>Bira stavku po redu, kao korisnik.</summary>
    public void Select(int index) => _comboBox.SelectedIndex = index;

    public void Dispose() => _comboBox.Dispose();

    private int IndexOf(string value)
    {
        for (var index = 0; index < _choices.Count; index++)
        {
            if (string.Equals(_choices[index].Value as string, value, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private void OnSelectedIndexChanged(object? sender, EventArgs e)
    {
        var index = _comboBox.SelectedIndex;
        if (_isUpdating || index < 0 || _choices[index].Value is not string value)
        {
            return;
        }

        _value = value;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }
}
