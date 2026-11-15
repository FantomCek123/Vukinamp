using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using VuknamP.Core.Playlists;
using VuknamP.Core.Tracks;
using VuknamP.Playback.History;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Queueing;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Transitions;

namespace VuknamP.Infrastructure.Session.Json;

/// <summary>
/// Prevodi <see cref="PlaybackSessionState"/> u JSON dokument i nazad. Čitanje je tolerantno: neispravna stavka
/// (nepoznata vrsta pesme, loš Id, nepoznata plejlista) se preskače i prijavljuje, a ostatak sesije se učitava.
/// </summary>
internal sealed class SessionDocumentMapper
{
    /// <summary>Verzija formata koju ovaj kod piše. Povećava se samo kad se značenje postojećih polja menja.</summary>
    public const int CurrentVersion = 1;

    private readonly ImmutableArray<ISessionLocationCodec> _codecs;
    private readonly FrozenDictionary<string, ISessionLocationCodec> _codecsByKind;

    public SessionDocumentMapper(IEnumerable<ISessionLocationCodec> codecs)
    {
        ArgumentNullException.ThrowIfNull(codecs);

        _codecs = [.. codecs];
        if (_codecs.IsEmpty)
        {
            throw new ArgumentException("Potreban je bar jedan codec.", nameof(codecs));
        }

        var byKind = new Dictionary<string, ISessionLocationCodec>(StringComparer.Ordinal);
        foreach (var codec in _codecs)
        {
            if (codec is null)
            {
                throw new ArgumentException("Spisak codec-a ne sme da sadrži null.", nameof(codecs));
            }

            if (string.IsNullOrWhiteSpace(codec.Kind) || !byKind.TryAdd(codec.Kind, codec))
            {
                throw new ArgumentException($"Vrsta codec-a '{codec.Kind}' je prazna ili se ponavlja.", nameof(codecs));
            }
        }

        _codecsByKind = byKind.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Pravi dokument za upis. Pesma čiju lokaciju nijedan codec ne zna se izostavlja i prijavljuje.</summary>
    public SessionDocument ToDocument(PlaybackSessionState state, ICollection<string> issues)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(issues);

        var selection = state.Selection;
        var (historyEntries, historyPosition) = FormatTracks(
            selection.History.Entries, selection.History.Position, issues);

        return new SessionDocument
        {
            Version = CurrentVersion,
            Playlists = [.. state.Playlists.Select(p => new PlaylistDocument { Id = p.Id.ToString(), Path = p.FilePath })],
            Transition = new TransitionDocument
            {
                Elapsed = state.Transition.Elapsed,
                IsPaused = state.Transition.IsPaused,
                IsEnabled = state.Transition.IsEnabled,
            },
            Modes = new ModesDocument { Shuffle = state.Modes.Shuffle, Repeat = state.Modes.Repeat },
            Selection = new SelectionDocument
            {
                Queue = FormatTracks(selection.Queue.Tracks, PlaybackHistory.NoPosition, issues).Tracks,
                History = new HistoryDocument { Entries = historyEntries, Position = historyPosition },
                Cycles = FormatCycles(selection.Cycles),
                Recent = [.. selection.Cycles.Recent.Items.Select(id => id.Value)],
                Credits =
                [
                    .. selection.Credits.Values
                        .Select(pair => new CreditDocument { PlaylistId = pair.Key.ToString(), Credit = pair.Value })
                        .OrderBy(credit => credit.PlaylistId, StringComparer.Ordinal),
                ],
            },
            ResumePosition = state.ResumePosition,
            Volume = state.Volume,
            Balance = state.Balance,
            Muted = state.Muted,
            Windows = FormatWindows(state.Windows),
        };
    }

    /// <summary>Pravi stanje od pročitanog dokumenta; sve što je preskočeno ili popravljeno ide u <paramref name="issues"/>.</summary>
    public PlaybackSessionState FromDocument(SessionDocument document, ICollection<string> issues)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(issues);

        if (document.Version > CurrentVersion)
        {
            issues.Add($"Sesija je zapisana novijim formatom ({document.Version}); čita se samo ono što je poznato.");
        }

        var playlists = ParsePlaylists(document.Playlists, issues);
        var playlistIds = playlists.Select(p => p.Id).ToHashSet();

        return new PlaybackSessionState
        {
            Playlists = playlists,
            Transition = ParseTransition(document.Transition, issues),
            Modes = new PlaybackModes(document.Modes?.Shuffle ?? false, document.Modes?.Repeat ?? false),
            Selection = ParseSelection(document.Selection, playlistIds, issues),
            ResumePosition = NonNegative(document.ResumePosition, "pozicija u poslednjoj pesmi", issues),
            Volume = InRange(
                document.Volume, PlaybackSessionState.MinVolume, PlaybackSessionState.MaxVolume, PlaybackSessionState.DefaultVolume, "glasnoća", issues),
            Balance = InRange(
                document.Balance, PlaybackSessionState.MinBalance, PlaybackSessionState.MaxBalance, PlaybackSessionState.DefaultBalance, "balans", issues),
            Muted = document.Muted ?? false,
            Windows = ParseWindows(document.Windows, issues),
        };
    }

    private static WindowsDocument FormatWindows(WindowLayout windows) => new()
    {
        PlaylistVisible = windows.PlaylistVisible,
        DoubleSize = windows.DoubleSize,
        Main = FormatPoint(windows.MainLocation),
        Playlist = FormatPoint(windows.PlaylistLocation),
        PlaylistSize = FormatSize(windows.PlaylistSize),
        Preferences = FormatPoint(windows.PreferencesLocation),
        Transition = FormatPoint(windows.TransitionLocation),
        Search = FormatPoint(windows.SearchLocation),
        SearchSize = FormatSize(windows.SearchSize),
        VideoVisible = windows.VideoVisible,
        VideoClosed = windows.VideoClosed,
        Video = FormatPoint(windows.VideoLocation),
        VideoSize = FormatSize(windows.VideoSize),
        VisualizationVisible = windows.VisualizationVisible,
        Visualization = FormatPoint(windows.VisualizationLocation),
        VisualizationSize = FormatSize(windows.VisualizationSize),
    };

    private static SizeDocument? FormatSize(WindowSize? size) =>
        size is null ? null : new SizeDocument { Width = size.Width, Height = size.Height };

    private static PointDocument? FormatPoint(WindowPoint? point) =>
        point is null ? null : new PointDocument { X = point.X, Y = point.Y };

    // Nedostajući položaj (stariji fajl) je podrazumevan bez prijave; neispravan se prijavljuje i izostavlja.
    private static WindowLayout ParseWindows(WindowsDocument? document, ICollection<string> issues)
    {
        if (document is null)
        {
            return WindowLayout.Default;
        }

        return new WindowLayout
        {
            PlaylistVisible = document.PlaylistVisible,
            DoubleSize = document.DoubleSize ?? WindowLayout.Default.DoubleSize,
            MainLocation = ParsePoint(document.Main, "glavni prozor", issues),
            PlaylistLocation = ParsePoint(document.Playlist, "prozor plejliste", issues),
            PlaylistSize = ParseSize(document.PlaylistSize, "prozora plejliste", issues),
            PreferencesLocation = ParsePoint(document.Preferences, "Preferences", issues),
            TransitionLocation = ParsePoint(document.Transition, "Transition properties", issues),
            SearchLocation = ParsePoint(document.Search, "pretraga fajlova", issues),
            SearchSize = ParseSize(document.SearchSize, "prozora pretrage", issues),
            VideoVisible = document.VideoVisible ?? false,
            VideoClosed = document.VideoClosed ?? false,
            VideoLocation = ParsePoint(document.Video, "prozor Video", issues),
            VideoSize = ParseSize(document.VideoSize, "prozora Video", issues),
            VisualizationVisible = document.VisualizationVisible ?? false,
            VisualizationLocation = ParsePoint(document.Visualization, "prozor Visualization", issues),
            VisualizationSize = ParseSize(document.VisualizationSize, "prozora Visualization", issues),
        };
    }

    private static WindowSize? ParseSize(SizeDocument? document, string what, ICollection<string> issues)
    {
        if (document is null)
        {
            return null;
        }

        if (WindowSize.IsValid(document.Width, document.Height))
        {
            return new WindowSize(document.Width, document.Height);
        }

        issues.Add($"Neispravna veličina {what} ({document.Width}×{document.Height}); koristi se podrazumevana.");
        return null;
    }

    private static WindowPoint? ParsePoint(PointDocument? document, string what, ICollection<string> issues)
    {
        if (document is null)
        {
            return null;
        }

        if (WindowPoint.IsValid(document.X, document.Y))
        {
            return new WindowPoint(document.X, document.Y);
        }

        issues.Add($"Neispravan položaj prozora ({what}: {document.X}, {document.Y}); koristi se podrazumevani.");
        return null;
    }

    // Nedostajuća vrednost (stariji fajl) je podrazumevana bez prijave; neispravna se prijavljuje.
    private static float InRange(float? value, float minimum, float maximum, float fallback, string what, ICollection<string> issues)
    {
        if (value is not { } number)
        {
            return fallback;
        }

        if (PlaybackSessionState.IsInRange(number, minimum, maximum))
        {
            return number;
        }

        issues.Add($"Neispravna vrednost ({what}: {number}); koristi se podrazumevana.");
        return fallback;
    }

    private (List<TrackDocument> Tracks, int Position) FormatTracks(
        ImmutableArray<Track> tracks,
        int position,
        ICollection<string> issues)
    {
        var documents = new List<TrackDocument>(tracks.Length);
        var kept = new bool[tracks.Length];

        for (var i = 0; i < tracks.Length; i++)
        {
            if (TryFormatTrack(tracks[i], out var document))
            {
                documents.Add(document);
                kept[i] = true;
            }
            else
            {
                issues.Add($"Pesma {tracks[i].Id} nije sačuvana: nijedan codec ne zna njenu lokaciju.");
            }
        }

        return (documents, RemapPosition(kept, position));
    }

    private bool TryFormatTrack(Track track, [NotNullWhen(true)] out TrackDocument? document)
    {
        foreach (var codec in _codecs)
        {
            if (codec.TryFormat(track.Location, out var value))
            {
                document = new TrackDocument
                {
                    Kind = codec.Kind,
                    Location = value,
                    Title = track.Title.Length > 0 ? track.Title : null,
                    Artist = track.Artist.Length > 0 ? track.Artist : null,
                    Duration = track.Duration,
                };
                return true;
            }
        }

        document = null;
        return false;
    }

    private static List<CycleDocument> FormatCycles(PlaybackCycles cycles) =>
    [
        .. cycles.Cycles
            .Select(pair => new CycleDocument
            {
                PlaylistId = pair.Key.ToString(),
                Played = [.. pair.Value.Played.Select(id => id.Value).Order(StringComparer.Ordinal)],
                LastPicked = pair.Value.LastPicked?.Value,
            })
            .OrderBy(cycle => cycle.PlaylistId, StringComparer.Ordinal),
    ];

    private static ImmutableArray<SessionPlaylist> ParsePlaylists(
        IReadOnlyList<PlaylistDocument?>? documents,
        ICollection<string> issues)
    {
        var playlists = ImmutableArray.CreateBuilder<SessionPlaylist>();
        var seen = new HashSet<PlaylistId>();

        foreach (var document in documents ?? [])
        {
            if (!PlaylistId.TryParse(document?.Id, out var id) ||
                string.IsNullOrWhiteSpace(document?.Path) ||
                !Path.IsPathFullyQualified(document.Path))
            {
                issues.Add($"Plejlista '{document?.Id}' ({document?.Path}) je preskočena: neispravan Id ili putanja.");
                continue;
            }

            if (!seen.Add(id))
            {
                issues.Add($"Plejlista {id} se ponavlja; ostaje prvo pojavljivanje.");
                continue;
            }

            playlists.Add(new SessionPlaylist(id, document.Path));
        }

        return playlists.ToImmutable();
    }

    private static TransitionClockState ParseTransition(TransitionDocument? document, ICollection<string> issues) =>
        document is null
            ? TransitionClockState.Initial
            : new TransitionClockState
            {
                Elapsed = NonNegative(document.Elapsed, "vreme tranzicije", issues),
                IsPaused = document.IsPaused,
                IsEnabled = document.IsEnabled ?? true,
            };

    private TrackSelectionState ParseSelection(
        SelectionDocument? document,
        HashSet<PlaylistId> playlistIds,
        ICollection<string> issues)
    {
        if (document is null)
        {
            return TrackSelectionState.Empty;
        }

        var queue = ParseTracks(document.Queue, PlaybackHistory.NoPosition, "queue", issues).Tracks;
        var history = ParseHistory(document.History, issues);
        var recent = new RecentTracks(ParseTrackIds(document.Recent, "nedavne pesme", issues));

        return TrackSelectionState.Empty with
        {
            Queue = new PlayQueue(queue),
            History = history,
            Cycles = new PlaybackCycles(ParseCycles(document.Cycles, playlistIds, issues), recent),
            Credits = new PlaylistCredits(ParseCredits(document.Credits, playlistIds, issues)),
        };
    }

    private PlaybackHistory ParseHistory(HistoryDocument? document, ICollection<string> issues)
    {
        var entries = document?.Entries ?? [];
        if (entries.Count == 0)
        {
            return PlaybackHistory.Empty;
        }

        var position = document!.Position;
        if (position < 0 || position >= entries.Count)
        {
            issues.Add($"Pozicija istorije {position} je van opsega; uzima se poslednja pesma.");
            position = entries.Count - 1;
        }

        var (tracks, remapped) = ParseTracks(entries, position, "istorija", issues);
        return new PlaybackHistory(tracks, remapped);
    }

    private (List<Track> Tracks, int Position) ParseTracks(
        IReadOnlyList<TrackDocument?>? documents,
        int position,
        string where,
        ICollection<string> issues)
    {
        documents ??= [];
        var tracks = new List<Track>(documents.Count);
        var kept = new bool[documents.Count];

        for (var i = 0; i < documents.Count; i++)
        {
            if (TryParseTrack(documents[i], out var track))
            {
                tracks.Add(track);
                kept[i] = true;
            }
            else
            {
                issues.Add($"Pesma '{documents[i]?.Kind}:{documents[i]?.Location}' ({where}) je preskočena: nepoznata vrsta ili neispravna lokacija.");
            }
        }

        return (tracks, RemapPosition(kept, position));
    }

    private bool TryParseTrack(TrackDocument? document, [NotNullWhen(true)] out Track? track)
    {
        track = null;

        if (document?.Kind is not { } kind ||
            document.Location is not { } value ||
            !_codecsByKind.TryGetValue(kind, out var codec) ||
            !codec.TryParse(value, out var location))
        {
            return false;
        }

        track = new Track(location)
        {
            Title = document.Title ?? string.Empty,
            Artist = document.Artist ?? string.Empty,
            Duration = document.Duration is { } duration && duration >= TimeSpan.Zero ? duration : null,
        };
        return true;
    }

    private static List<KeyValuePair<PlaylistId, PlaylistCycle>> ParseCycles(
        IReadOnlyList<CycleDocument?>? documents,
        HashSet<PlaylistId> playlistIds,
        ICollection<string> issues)
    {
        var cycles = new List<KeyValuePair<PlaylistId, PlaylistCycle>>();
        var seen = new HashSet<PlaylistId>();

        foreach (var document in documents ?? [])
        {
            if (!PlaylistId.TryParse(document?.PlaylistId, out var id) || !playlistIds.Contains(id) || !seen.Add(id))
            {
                issues.Add($"Ciklus plejliste '{document?.PlaylistId}' je preskočen: plejlista nije otvorena ili se ponavlja.");
                continue;
            }

            var played = ParseTrackIds(document!.Played, $"ciklus {id}", issues);
            TrackId? lastPicked = TrackId.TryParse(document.LastPicked, out var anchor) ? anchor : null;
            cycles.Add(new(id, new PlaylistCycle(played, lastPicked)));
        }

        return cycles;
    }

    private static List<KeyValuePair<PlaylistId, double>> ParseCredits(
        IReadOnlyList<CreditDocument?>? documents,
        HashSet<PlaylistId> playlistIds,
        ICollection<string> issues)
    {
        var credits = new List<KeyValuePair<PlaylistId, double>>();
        var seen = new HashSet<PlaylistId>();

        foreach (var document in documents ?? [])
        {
            if (!PlaylistId.TryParse(document?.PlaylistId, out var id) ||
                !playlistIds.Contains(id) ||
                !double.IsFinite(document!.Credit) ||
                !seen.Add(id))
            {
                issues.Add($"Kredit plejliste '{document?.PlaylistId}' je preskočen.");
                continue;
            }

            credits.Add(new(id, document.Credit));
        }

        return credits;
    }

    private static List<TrackId> ParseTrackIds(IReadOnlyList<string?>? values, string where, ICollection<string> issues)
    {
        var ids = new List<TrackId>();
        foreach (var value in values ?? [])
        {
            if (TrackId.TryParse(value, out var id))
            {
                ids.Add(id);
            }
            else
            {
                issues.Add($"Neispravan TrackId '{value}' ({where}) je preskočen.");
            }
        }

        return ids;
    }

    private static TimeSpan NonNegative(TimeSpan value, string what, ICollection<string> issues)
    {
        if (value >= TimeSpan.Zero)
        {
            return value;
        }

        issues.Add($"Negativna vrednost ({what}: {value}) je zamenjena nulom.");
        return TimeSpan.Zero;
    }

    /// <summary>
    /// Pozicija posle izbacivanja stavki: poslednja zadržana stavka na ili pre stare pozicije; ako je nema,
    /// prva zadržana; ako nijedna nije zadržana, <see cref="PlaybackHistory.NoPosition"/>.
    /// </summary>
    private static int RemapPosition(bool[] kept, int position)
    {
        if (position < 0)
        {
            return PlaybackHistory.NoPosition;
        }

        var keptTotal = kept.Count(k => k);
        if (keptTotal == 0)
        {
            return PlaybackHistory.NoPosition;
        }

        var keptUpToPosition = 0;
        for (var i = 0; i <= position && i < kept.Length; i++)
        {
            if (kept[i])
            {
                keptUpToPosition++;
            }
        }

        return Math.Max(keptUpToPosition - 1, 0);
    }
}
