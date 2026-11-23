namespace VukinamP.Tests.Playback;

/// <summary>Kontekst koji ne izvršava poslato odmah nego ga pamti, kao UI nit koja će ga obraditi kasnije.</summary>
internal sealed class RecordingSynchronizationContext : SynchronizationContext
{
    private readonly Lock _gate = new();
    private readonly Queue<(SendOrPostCallback Callback, object? State)> _posted = new();

    public int PostedCount
    {
        get
        {
            lock (_gate)
            {
                return _posted.Count;
            }
        }
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        lock (_gate)
        {
            _posted.Enqueue((d, state));
        }
    }

    /// <summary>Izvršava sve poslato do sada, kao petlja poruka UI niti.</summary>
    public void RunAll()
    {
        while (true)
        {
            (SendOrPostCallback Callback, object? State) item;
            lock (_gate)
            {
                if (!_posted.TryDequeue(out item))
                {
                    return;
                }
            }

            item.Callback(item.State);
        }
    }
}
