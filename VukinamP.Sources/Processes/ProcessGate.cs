namespace VukinamP.Sources.Processes;

/// <summary>
/// Ograničava koliko procesa istog programa radi istovremeno (zajednički ulaz), a jednom poslu daje isključiv pristup
/// (ažuriranje alata menja njegov fajl, pa nijedan proces tada ne sme da radi). Isključiv ulaz uzima sva mesta, jedno
/// po jedno; čekanje je po redu dolaska, pa novi zajednički ulazi ne mogu da ga preteknu zauvek. Ko drži zajednički
/// ulaz ne sme da čeka isključiv (to bi bio zastoj): prvo pusti svoje mesto.
/// </summary>
public sealed class ProcessGate : IDisposable
{
    private readonly int _capacity;
    private readonly SemaphoreSlim _slots;
    private readonly SemaphoreSlim _exclusive = new(1, 1);

    public ProcessGate(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
        _slots = new SemaphoreSlim(capacity, capacity);
    }

    /// <summary>Koliko je mesta trenutno slobodno (testovi).</summary>
    public int AvailableSlots => _slots.CurrentCount;

    /// <summary>Jedno mesto za jedan proces; oslobađa se sa <c>Dispose</c>.</summary>
    public async Task<IDisposable> EnterSharedAsync(CancellationToken cancellationToken = default)
    {
        await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Release(() => _slots.Release());
    }

    /// <summary>Sva mesta odjednom (čeka da se završe procesi koji rade); oslobađa se sa <c>Dispose</c>.</summary>
    public async Task<IDisposable> EnterExclusiveAsync(CancellationToken cancellationToken = default)
    {
        await _exclusive.WaitAsync(cancellationToken).ConfigureAwait(false);

        var taken = 0;
        try
        {
            for (; taken < _capacity; taken++)
            {
                await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            if (taken > 0)
            {
                _slots.Release(taken);
            }

            _exclusive.Release();
            throw;
        }

        return new Release(() =>
        {
            _slots.Release(_capacity);
            _exclusive.Release();
        });
    }

    public void Dispose()
    {
        _slots.Dispose();
        _exclusive.Dispose();
    }

    private sealed class Release(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
