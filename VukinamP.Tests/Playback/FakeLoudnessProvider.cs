using VukinamP.Core.Loudness;
using VukinamP.Core.Media;

namespace VukinamP.Tests.Playback;

/// <summary>
/// Glasnoća bez merenja: fajl iz <see cref="Known"/> je "u kešu" (odgovor odmah), a za ostale merenje traje dok test
/// ne pozove <see cref="Complete"/>. Fajl iz <see cref="FailingPaths"/> baca izuzetak.
/// </summary>
internal sealed class FakeLoudnessProvider : ILoudnessProvider
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, TaskCompletionSource<TrackLoudness?>> _pending = [];
    private readonly Dictionary<string, CancellationToken> _tokens = [];
    private readonly List<string> _requests = [];

    public Dictionary<string, TrackLoudness?> Known { get; } = [];

    public HashSet<string> FailingPaths { get; } = [];

    public IReadOnlyList<string> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public Task<TrackLoudness?> GetLoudnessAsync(PlayableMedia media, CancellationToken cancellationToken = default)
    {
        var path = media.FilePath;

        lock (_gate)
        {
            _requests.Add(path);
            _tokens[path] = cancellationToken;

            if (FailingPaths.Contains(path))
            {
                throw new InvalidOperationException("Merenje je puklo.");
            }

            if (Known.TryGetValue(path, out var known))
            {
                return Task.FromResult(known);
            }

            var pending = new TaskCompletionSource<TrackLoudness?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[path] = pending;
            return pending.Task.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Merenje fajla je završeno.</summary>
    public void Complete(string path, TrackLoudness? loudness)
    {
        lock (_gate)
        {
            _pending[path].TrySetResult(loudness);
        }
    }

    /// <summary>Token poslednjeg zahteva za fajl (da li ga je kontroler prekinuo).</summary>
    public CancellationToken TokenFor(string path)
    {
        lock (_gate)
        {
            return _tokens[path];
        }
    }
}
