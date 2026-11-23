namespace VukinamP.Infrastructure.Session.Json;

/// <summary>
/// Koren JSON fajla sesije. Oblik je odvojen od domenskih tipova, da format ostane stabilan kad se kod menja.
/// Sva polja su opciona: nedostajuće polje znači podrazumevanu vrednost, pa stari fajl važi i posle dodavanja novih.
/// Id-jevi su stringovi, da jedan neispravan unos ne obori čitanje celog fajla.
/// </summary>
internal sealed record SessionDocument
{
    public int Version { get; init; }

    public IReadOnlyList<PlaylistDocument>? Playlists { get; init; }

    public TransitionDocument? Transition { get; init; }

    public ModesDocument? Modes { get; init; }

    public SelectionDocument? Selection { get; init; }

    public TimeSpan ResumePosition { get; init; }

    public float? Volume { get; init; }

    public float? Balance { get; init; }

    public bool? Muted { get; init; }

    public WindowsDocument? Windows { get; init; }
}
