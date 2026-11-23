using System.Collections.Concurrent;
using VukinamP.Core.Loudness;

namespace VukinamP.Tests.Infrastructure;

/// <summary>
/// Merač bez dekodovanja: vraća zadatu glasnoću, a dok je <see cref="Gate"/> zatvorena, merenje "traje" (i može da se
/// prekine). Fajl iz <see cref="FailingPaths"/> ne može da se izmeri.
/// </summary>
internal sealed class FakeLoudnessAnalyzer : ILoudnessAnalyzer, IDisposable
{
    public static readonly TrackLoudness DefaultResult = new(-20, 0.5);

    private readonly ConcurrentQueue<string> _calls = new();
    private CancellationToken _lastToken;

    public ConcurrentDictionary<string, TrackLoudness> Results { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ConcurrentDictionary<string, bool> FailingPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ako postoji, merenje čeka dok se kapija ne otvori.</summary>
    public ManualResetEventSlim? Gate { get; init; }

    /// <summary>Oslobađa se na početku svakog merenja.</summary>
    public SemaphoreSlim Started { get; } = new(0);

    public IReadOnlyList<string> Calls => [.. _calls];

    public CancellationToken LastToken => _lastToken;

    public TrackLoudness Analyze(string filePath, CancellationToken cancellationToken)
    {
        _calls.Enqueue(filePath);
        _lastToken = cancellationToken;
        Started.Release();

        Gate?.Wait(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (FailingPaths.ContainsKey(filePath))
        {
            throw new IOException("Fajl ne može da se dekoduje.");
        }

        return Results.TryGetValue(filePath, out var result) ? result : DefaultResult;
    }

    public void Dispose()
    {
        Gate?.Set();
        Gate?.Dispose();
        Started.Dispose();
    }
}
