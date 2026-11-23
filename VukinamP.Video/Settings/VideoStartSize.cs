namespace VukinamP.Video.Settings;

/// <summary>
/// Kakav je prozor "Video" kad krene pesma sa slikom. Prozor ima samo jednu veličinu (desno od glavnog prozora, kao na
/// slici korisnika) ili ceo ekran; ostale veličine su uklonjene na zahtev korisnika posle koraka 34.
/// </summary>
public enum VideoStartSize
{
    /// <summary>Prozor stalne veličine pored glavnog prozora.</summary>
    Window,

    /// <summary>Ceo ekran.</summary>
    Fullscreen,
}
