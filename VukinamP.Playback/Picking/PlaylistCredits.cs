using System.Collections.Immutable;
using VukinamP.Core.Playlists;

namespace VukinamP.Playback.Picking;

/// <summary>
/// Krediti deficit metoda, po plejlisti. Nepromenljivi su i deo su stanja sesije;
/// plejlista koje nema u rečniku ima kredit 0.
/// </summary>
public sealed class PlaylistCredits
{
    public const double NoCredit = 0.0;

    public PlaylistCredits(IEnumerable<KeyValuePair<PlaylistId, double>> credits)
    {
        ArgumentNullException.ThrowIfNull(credits);

        var builder = ImmutableDictionary.CreateBuilder<PlaylistId, double>();
        foreach (var (id, credit) in credits)
        {
            if (id.IsEmpty)
            {
                throw new ArgumentException("Kredit ne može da pripada praznom PlaylistId-ju.", nameof(credits));
            }

            if (!double.IsFinite(credit))
            {
                throw new ArgumentException($"Kredit plejliste {id} nije konačan broj.", nameof(credits));
            }

            if (!builder.TryAdd(id, credit))
            {
                throw new ArgumentException($"Kredit plejliste {id} se ponavlja.", nameof(credits));
            }
        }

        Values = builder.ToImmutable();
    }

    public static PlaylistCredits Empty { get; } = new([]);

    public ImmutableDictionary<PlaylistId, double> Values { get; }

    public int Count => Values.Count;

    public double GetCredit(PlaylistId id) => Values.GetValueOrDefault(id, NoCredit);
}
