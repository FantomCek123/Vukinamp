using VukinamP.Core.Settings;

namespace VukinamP.UI.Preferences;

/// <summary>Jedno podešavanje na strani dijaloga: naziv, editor, opis sa podrazumevanom vrednošću i poruka o grešci.</summary>
internal sealed record SettingRow(
    ISettingDefinition Definition,
    ISettingEditor Editor,
    Control NameControl,
    Label DescriptionLabel,
    Label ErrorLabel);
