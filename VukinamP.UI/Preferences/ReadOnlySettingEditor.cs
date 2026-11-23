using System.Globalization;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>
/// Rezerva za vrstu podešavanja za koju dijalog još nema editor: vrednost se samo prikazuje, pa nova vrsta ne ruši
/// dijalog. <see cref="SettingEditors"/> dobija pravi editor kad vrsta zatreba.
/// </summary>
public sealed class ReadOnlySettingEditor : ISettingEditor
{
    private readonly ISettingDefinition _definition;
    private readonly Label _label;
    private object _value;

    public ReadOnlySettingEditor(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        _definition = definition;
        _label = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        _value = definition.DefaultValue;
        Value = _value;
    }

    // Korisnik ne može da menja vrednost, pa se događaj nikad ne diže.
    public event EventHandler? ValueChanged
    {
        add { }
        remove { }
    }

    public Control Control => _label;

    public bool ShowsName => false;

    public object Value
    {
        get => _value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _value = value;
            _label.Text = SettingValueText.Format(_definition, value, CultureInfo.CurrentCulture);
        }
    }

    public bool Enabled
    {
        get => _label.Enabled;
        set => _label.Enabled = value;
    }

    public void Commit()
    {
        // Korisnik ne menja vrednost; nema nepotvrđenog teksta.
    }

    public void Dispose() => _label.Dispose();
}
