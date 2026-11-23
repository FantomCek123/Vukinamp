using VukinamP.Core.Playlists;

namespace VukinamP.Playback.Picking;

/// <summary>Rezultat jednog izbora: izabrana plejlista i novi krediti koje treba upisati u stanje sesije.</summary>
public sealed record PlaylistPickResult
{
    public const int NoIndex = -1;

    private PlaylistPickResult(PlaylistPickKind kind, PlaylistId? selectedId, int selectedIndex, PlaylistCredits credits)
    {
        Kind = kind;
        SelectedId = selectedId;
        SelectedIndex = selectedIndex;
        Credits = credits;
    }

    public PlaylistPickKind Kind { get; }

    /// <summary>Izabrana plejlista; null kad je <see cref="Kind"/> = <see cref="PlaylistPickKind.None"/>.</summary>
    public PlaylistId? SelectedId { get; }

    /// <summary>Pozicija izabrane plejliste u spisku kandidata ili <see cref="NoIndex"/>.</summary>
    public int SelectedIndex { get; }

    public PlaylistCredits Credits { get; }

    public bool HasSelection => Kind != PlaylistPickKind.None;

    public static PlaylistPickResult Selected(PlaylistPickKind kind, PlaylistId id, int index, PlaylistCredits credits)
    {
        if (kind == PlaylistPickKind.None)
        {
            throw new ArgumentException("Izbor sa plejlistom ne može biti vrste None.", nameof(kind));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentNullException.ThrowIfNull(credits);

        return new PlaylistPickResult(kind, id, index, credits);
    }

    public static PlaylistPickResult Nothing(PlaylistCredits credits)
    {
        ArgumentNullException.ThrowIfNull(credits);

        return new PlaylistPickResult(PlaylistPickKind.None, null, NoIndex, credits);
    }
}
