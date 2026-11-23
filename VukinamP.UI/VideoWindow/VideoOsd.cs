namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Natpis na slici (OSD; čista logika, vreme zadaje pozivalac): naziv pesme kad krene, ili kratko obaveštenje
/// (kašnjenje zvuka, odnos stranica, snimak slike). Novi natpis zamenjuje stari.
/// </summary>
public sealed class VideoOsd
{
    /// <summary>Koliko se vidi naziv pesme kad pesma krene.</summary>
    public static readonly TimeSpan TitleDuration = TimeSpan.FromSeconds(4);

    /// <summary>Koliko se vidi kratko obaveštenje.</summary>
    public static readonly TimeSpan NoticeDuration = TimeSpan.FromSeconds(2);

    private string? _text;
    private TimeSpan _until;

    /// <summary>Prikazuje <paramref name="text"/> od <paramref name="now"/> tokom <paramref name="duration"/>.</summary>
    public void Show(string text, TimeSpan now, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(text);

        _text = text.Length == 0 ? null : text;
        _until = now + duration;
    }

    public void Clear() => _text = null;

    /// <summary>Natpis koji se vidi u trenutku <paramref name="now"/>; null kad ga nema ili je istekao.</summary>
    public string? GetText(TimeSpan now)
    {
        if (_text is not null && now >= _until)
        {
            _text = null;
        }

        return _text;
    }
}
