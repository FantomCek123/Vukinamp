using VukinamP.Core.Playlists;

namespace VukinamP.Playback.Picking;

/// <summary>
/// Izbor plejliste "deficit" metodom: pri svakom izboru svaka plejlista dobija kredit jednak svojoj težini,
/// bira se ona sa najvećim kreditom i kredit joj se umanji za 1. Tako izbor prati težine i na kratkom intervalu.
/// </summary>
/// <remarks>
/// <para>
/// Prazna ili iscrpljena plejlista se preskače, a težine dostupnih se srazmerno uvećavaju tako da zbiru daju 1.
/// Plejlista bez težine nikad nije izabrana deficit metodom.
/// </para>
/// <para>
/// Kredit čuvaju samo plejliste koje učestvuju u izboru (dostupne, sa težinom). Ostalima se kredit briše,
/// pa stari ostatak ne utiče na izbor kad plejlista ponovo dobije težinu, a uklonjena plejlista ne ostavlja stanje.
/// </para>
/// <para>
/// Ako nijedna plejlista sa težinom nije dostupna, uzima se najbliža sledeća dostupna plejlista po redu
/// (posle poslednje plejliste sa težinom); ako takve nema, najbliža dostupna pre nje.
/// </para>
/// </remarks>
public sealed class DeficitPlaylistPicker : IPlaylistPicker
{
    // Ukupna (normalizovana) težina koja se podeli po izboru; toliko se i oduzme izabranoj plejlisti.
    private const double PickCost = 1.0;

    private const double NoWeight = 0.0;
    private const int NotFound = -1;

    public static DeficitPlaylistPicker Instance { get; } = new();

    public PlaylistPickResult Pick(IReadOnlyList<PlaylistCandidate> candidates, PlaylistCredits credits)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(credits);
        Validate(candidates);

        var availableWeight = AvailableWeight(candidates);

        return availableWeight > NoWeight
            ? PickWeighted(candidates, credits, availableWeight)
            : PickFallback(candidates);
    }

    private static PlaylistPickResult PickWeighted(
        IReadOnlyList<PlaylistCandidate> candidates,
        PlaylistCredits credits,
        double availableWeight)
    {
        var updated = new Dictionary<PlaylistId, double>(candidates.Count);
        var bestIndex = NotFound;
        var bestCredit = double.NegativeInfinity;

        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (!Participates(candidate))
            {
                continue;
            }

            var credit = credits.GetCredit(candidate.Id) + candidate.Weight / availableWeight;
            updated[candidate.Id] = credit;

            // Strogo veće: kod jednakih kredita prednost ima ranija plejlista, pa je izbor deterministički.
            if (credit > bestCredit)
            {
                bestCredit = credit;
                bestIndex = i;
            }
        }

        var selected = candidates[bestIndex];
        updated[selected.Id] = bestCredit - PickCost;

        return PlaylistPickResult.Selected(PlaylistPickKind.Weighted, selected.Id, bestIndex, new PlaylistCredits(updated));
    }

    private static PlaylistPickResult PickFallback(IReadOnlyList<PlaylistCandidate> candidates)
    {
        var index = FindFallbackIndex(candidates);

        // Niko ne učestvuje u deficit izboru, pa nijedan kredit ne ostaje.
        return index == NotFound
            ? PlaylistPickResult.Nothing(PlaylistCredits.Empty)
            : PlaylistPickResult.Selected(PlaylistPickKind.Fallback, candidates[index].Id, index, PlaylistCredits.Empty);
    }

    private static int FindFallbackIndex(IReadOnlyList<PlaylistCandidate> candidates)
    {
        var lastWeighted = NotFound;
        for (var i = candidates.Count - 1; i >= 0; i--)
        {
            if (candidates[i].Weight > NoWeight)
            {
                lastWeighted = i;
                break;
            }
        }

        // Prvo napred (smer tranzicije), pa unazad od poslednje plejliste sa težinom.
        for (var i = lastWeighted + 1; i < candidates.Count; i++)
        {
            if (candidates[i].IsAvailable)
            {
                return i;
            }
        }

        for (var i = lastWeighted - 1; i >= 0; i--)
        {
            if (candidates[i].IsAvailable)
            {
                return i;
            }
        }

        return NotFound;
    }

    private static double AvailableWeight(IReadOnlyList<PlaylistCandidate> candidates)
    {
        var sum = NoWeight;
        foreach (var candidate in candidates)
        {
            if (Participates(candidate))
            {
                sum += candidate.Weight;
            }
        }

        return sum;
    }

    private static bool Participates(PlaylistCandidate candidate) =>
        candidate.IsAvailable && candidate.Weight > NoWeight;

    private static void Validate(IReadOnlyList<PlaylistCandidate> candidates)
    {
        var seen = new HashSet<PlaylistId>();

        foreach (var candidate in candidates)
        {
            if (candidate.Id.IsEmpty)
            {
                throw new ArgumentException("Kandidat ima prazan PlaylistId.", nameof(candidates));
            }

            if (!double.IsFinite(candidate.Weight) || candidate.Weight < NoWeight)
            {
                throw new ArgumentException(
                    $"Težina plejliste {candidate.Id} mora biti konačan broj ≥ 0.", nameof(candidates));
            }

            if (!seen.Add(candidate.Id))
            {
                throw new ArgumentException($"Plejlista {candidate.Id} se ponavlja među kandidatima.", nameof(candidates));
            }
        }
    }
}
