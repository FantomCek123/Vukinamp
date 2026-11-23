using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>Padajući spisak ponuđenih vrednosti, po redosledu iz definicije (<see cref="SettingValueKind.Choice"/>).</summary>
public sealed class ChoiceSettingEditor : ISettingEditor
{
    private const int MinimumWidth = 160;

    private readonly IReadOnlyList<SettingChoice> _choices;
    private readonly ComboBox _comboBox;
    private object _value;
    private bool _isUpdating;

    public ChoiceSettingEditor(IChoiceSetting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);

        _choices = setting.Choices;
        _comboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = MinimumWidth };
        _comboBox.Items.AddRange([.. _choices.Select(choice => (object)choice.DisplayName)]);
        _comboBox.SelectedIndexChanged += OnSelectedIndexChanged;

        _value = setting.DefaultValue;
        Value = _value;
    }

    public event EventHandler? ValueChanged;

    public Control Control => _comboBox;

    public bool ShowsName => false;

    /// <summary>Izabrani red u spisku (−1 kad vrednost nije među ponuđenima), za testove.</summary>
    public int SelectedIndex => _comboBox.SelectedIndex;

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
                _comboBox.SelectedIndex = IndexOf(value);
            }
            finally
            {
                _isUpdating = false;
            }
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

    /// <summary>Bira ponuđenu vrednost po redu, kao korisnik.</summary>
    public void Select(int index) => _comboBox.SelectedIndex = index;

    private int IndexOf(object value)
    {
        for (var index = 0; index < _choices.Count; index++)
        {
            if (Equals(_choices[index].Value, value))
            {
                return index;
            }
        }

        return -1;
    }

    private void OnSelectedIndexChanged(object? sender, EventArgs e)
    {
        var index = _comboBox.SelectedIndex;
        if (_isUpdating || index < 0)
        {
            return;
        }

        _value = _choices[index].Value;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _comboBox.Dispose();
}
