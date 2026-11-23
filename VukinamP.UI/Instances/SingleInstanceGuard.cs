namespace VukinamP.UI.Instances;

/// <summary>
/// Vlasništvo nad mutex-om prve instance. Dok postoji, druga pokretanja sa istim ključem znaju da program radi.
/// </summary>
/// <remarks>
/// Mutex pripada niti koja ga je uzela, pa se <see cref="Dispose"/> poziva sa iste niti (glavna nit programa). Ako
/// program padne, Windows ga oslobađa sam (napušten mutex), pa sledeće pokretanje postaje prva instanca.
/// </remarks>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private bool _isDisposed;

    private SingleInstanceGuard(Mutex mutex)
    {
        _mutex = mutex;
    }

    /// <summary>Uzima mutex ako je slobodan (čeka najviše <paramref name="wait"/>); null kad ga drži druga instanca.</summary>
    public static SingleInstanceGuard? TryAcquire(string mutexName, TimeSpan wait)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);

        var mutex = new Mutex(initiallyOwned: false, mutexName);
        bool isOwned;
        try
        {
            isOwned = mutex.WaitOne(wait);
        }
        catch (AbandonedMutexException)
        {
            // Prethodna instanca je pala dok ga je držala; mutex je sada naš.
            isOwned = true;
        }

        if (isOwned)
        {
            return new SingleInstanceGuard(mutex);
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
