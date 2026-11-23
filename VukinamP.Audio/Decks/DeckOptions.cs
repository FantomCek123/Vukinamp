namespace VukinamP.Audio.Decks;

/// <summary>
/// Parametri deck-a: koliko zvuka dekoder drži unapred i koliko mora da bude spremno pre puštanja.
/// Važe za deck od pravljenja do kraja; nov deck (sledeća pesma) uzima nove vrednosti.
/// </summary>
public sealed record DeckOptions
{
    public static readonly TimeSpan MinBufferDuration = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan MaxBufferDuration = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultBufferDuration = TimeSpan.FromSeconds(3);

    public static readonly TimeSpan MinPrefillDuration = TimeSpan.FromMilliseconds(10);
    public static readonly TimeSpan MaxPrefillDuration = MaxBufferDuration;
    public static readonly TimeSpan DefaultPrefillDuration = TimeSpan.FromMilliseconds(250);

    public static DeckOptions Default { get; } = new();

    /// <summary>
    /// Veličina ring buffer-a: koliko dekodovanog zvuka čeka audio nit. Veće je otpornije na zastoje na slabim
    /// mašinama, ali troši više RAM-a (3 s na 48 kHz stereo je oko 1,1 MB po deck-u).
    /// Engine uz crossfade daje deck-u veći bafer (crossfade + <see cref="Engine.AudioEngineOptions.CrossfadeBufferMargin"/>),
    /// da se tačan kraj pesme zna pre početka prelaza.
    /// </summary>
    public TimeSpan BufferDuration
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinBufferDuration);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxBufferDuration);
            field = value;
        }
    } = DefaultBufferDuration;

    /// <summary>
    /// Koliko zvuka mora da bude dekodovano pre nego što je deck spreman (<see cref="Deck.Ready"/>).
    /// Manje je brži početak posle klika, veće je sigurnije na sporom disku. Ako je veće od bafera, važi ceo bafer.
    /// </summary>
    public TimeSpan PrefillDuration
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinPrefillDuration);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxPrefillDuration);
            field = value;
        }
    } = DefaultPrefillDuration;
}
