namespace VukinamP.UI.Settings;

/// <summary>Šta plejer radi kad se program pokrene.</summary>
public enum StartupAction
{
    /// <summary>Čeka korisnika (pesma i pozicija su spremne, kao posle Stop-a).</summary>
    Nothing,

    /// <summary>Odmah pušta poslednju pesmu (od zapamćene pozicije, ako je to uključeno).</summary>
    Play,
}
