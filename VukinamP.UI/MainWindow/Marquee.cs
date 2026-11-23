namespace VukinamP.UI.MainWindow;

/// <summary>
/// Pokretni natpis (naziv pesme): tekst koji ne staje u prostor polako klizi ulevo i ponavlja se posle razmaka.
/// Čista funkcija vremena, pa prikaz ne mora da pamti stanje.
/// </summary>
public static class Marquee
{
    /// <summary>Brzina klizanja u pikselima skina u sekundi.</summary>
    public const float DefaultSpeed = 20f;

    /// <summary>Razmak između kraja teksta i njegovog ponavljanja, u pikselima skina.</summary>
    public const float DefaultGap = 30f;

    /// <summary>Koliko dugo tekst stoji na početku pre nego što krene, da se početak pročita.</summary>
    public static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Pomak teksta ulevo (u celim pikselima) posle <paramref name="elapsed"/> od kad je tekst prikazan; 0 kad tekst
    /// staje u prostor. Pomak raste od 0 do širine teksta i razmaka, pa kreće ispočetka.
    /// </summary>
    public static int GetOffset(float textWidth, float areaWidth, TimeSpan elapsed, float speed = DefaultSpeed, float gap = DefaultGap)
    {
        if (textWidth <= areaWidth || elapsed <= StartDelay || speed <= 0)
        {
            return 0;
        }

        var cycle = textWidth + gap;
        var travelled = (elapsed - StartDelay).TotalSeconds * speed;
        return (int)(travelled % cycle);
    }

    /// <summary>Gde se crta ponovljeni tekst, u odnosu na početak prvog.</summary>
    public static float GetRepeatOffset(float textWidth, float gap = DefaultGap) => textWidth + gap;
}
