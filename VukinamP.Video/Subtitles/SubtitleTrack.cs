namespace VukinamP.Video.Subtitles;

/// <summary>
/// Titlovi jednog fajla, poređani po početku; daje tekst koji se vidi u zadatom trenutku snimka. Titlovi koji se
/// preklapaju vide se zajedno (stariji gore).
/// </summary>
public sealed class SubtitleTrack
{
    private const string LineSeparator = "\n";

    // Koliko se titlova pre poslednjeg započetog proverava (preklapanje); duži titlovi pre njih su retki i kratko vise.
    private const int OverlapLookBack = 16;

    private readonly SubtitleCue[] _cues;

    public SubtitleTrack(IEnumerable<SubtitleCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);

        _cues = [.. cues.Where(cue => cue.End > cue.Start && cue.Text.Length > 0).OrderBy(cue => cue.Start)];
    }

    public static SubtitleTrack Empty { get; } = new([]);

    public IReadOnlyList<SubtitleCue> Cues => _cues;

    public int Count => _cues.Length;

    /// <summary>Tekst koji se vidi u trenutku <paramref name="time"/> (vreme titlova); null kad nema titla.</summary>
    public string? GetText(TimeSpan time)
    {
        var last = FindLastStartedAt(time);
        if (last < 0)
        {
            return null;
        }

        string? single = null;
        List<string>? many = null;
        for (var index = Math.Max(0, last - OverlapLookBack); index <= last; index++)
        {
            var cue = _cues[index];
            if (cue.End <= time)
            {
                continue;
            }

            if (single is null)
            {
                single = cue.Text;
            }
            else
            {
                many ??= [single];
                many.Add(cue.Text);
            }
        }

        return many is null ? single : string.Join(LineSeparator, many);
    }

    // Poslednji titl koji je počeo do trenutka (binarna pretraga); −1 kad nijedan.
    private int FindLastStartedAt(TimeSpan time)
    {
        var low = 0;
        var high = _cues.Length - 1;
        var found = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (_cues[middle].Start <= time)
            {
                found = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return found;
    }
}
