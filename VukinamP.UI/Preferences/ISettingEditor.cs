namespace VukinamP.UI.Preferences;

/// <summary>
/// Kontrola za izmenu jednog podešavanja u dijalogu. Pravi je <see cref="SettingEditors"/> po vrsti vrednosti;
/// nova vrsta podešavanja dobija svoj editor bez izmene dijaloga. <see cref="IDisposable.Dispose"/> zatvara kontrolu.
/// </summary>
public interface ISettingEditor : IDisposable
{
    /// <summary>Kontrola koja se stavlja u red podešavanja.</summary>
    Control Control { get; }

    /// <summary>Da li kontrola sama prikazuje naziv podešavanja (npr. polje za potvrdu), pa red nema posebnu oznaku.</summary>
    bool ShowsName { get; }

    /// <summary>Vrednost u kontroli. Postavljanje iz koda ne diže <see cref="ValueChanged"/>.</summary>
    object Value { get; set; }

    bool Enabled { get; set; }

    /// <summary>
    /// Prihvata tekst koji je korisnik upisao a još nije potvrđen (npr. broj otkucan pa odmah Enter); ako se vrednost
    /// time promeni, diže <see cref="ValueChanged"/>. Dijalog ovo zove pre primene.
    /// </summary>
    void Commit();

    /// <summary>Korisnik je promenio vrednost.</summary>
    event EventHandler? ValueChanged;
}
