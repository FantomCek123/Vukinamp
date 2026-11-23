using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>Polje za potvrdu sa nazivom podešavanja (<see cref="SettingValueKind.Boolean"/>).</summary>
public sealed class BooleanSettingEditor : ISettingEditor
{
    private readonly CheckBox _checkBox;
    private bool _isUpdating;

    public BooleanSettingEditor(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        _checkBox = new CheckBox { Text = definition.DisplayName, AutoSize = true, Checked = definition.DefaultValue is true };
        _checkBox.CheckedChanged += (_, _) =>
        {
            if (!_isUpdating)
            {
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    public event EventHandler? ValueChanged;

    public Control Control => _checkBox;

    public bool ShowsName => true;

    public object Value
    {
        get => _checkBox.Checked;
        set
        {
            _isUpdating = true;
            try
            {
                _checkBox.Checked = value is true;
            }
            finally
            {
                _isUpdating = false;
            }
        }
    }

    public bool Enabled
    {
        get => _checkBox.Enabled;
        set => _checkBox.Enabled = value;
    }

    public void Commit()
    {
        // Vrednost se menja odmah pri kliku; nema nepotvrđenog teksta.
    }

    public void Dispose() => _checkBox.Dispose();
}
