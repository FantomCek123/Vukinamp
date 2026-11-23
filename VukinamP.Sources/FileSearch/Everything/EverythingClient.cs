using System.Runtime.InteropServices;
using static VukinamP.Sources.FileSearch.Everything.EverythingNativeMethods;

namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>
/// Pretraga preko programa Everything (voidtools), kad je pokrenut: upit ide porukom WM_COPYDATA njegovom skrivenom
/// prozoru, a odgovor stiže istom porukom našem prozoru za odgovore (<see cref="EverythingReplyWindow"/>). Everything
/// ima indeks svih NTFS diskova (čita MFT preko svog servisa) i odgovara za nekoliko milisekundi, pa lista traži samo
/// deo koji se vidi. Plejer ne instalira Everything i ne zavisi od njega: bez njega radi sopstveni indeks.
/// </summary>
/// <remarks>
/// Radi sa Everything 1.4 i 1.5 (alpha). Ako Everything radi sa većim pravima (kao administrator), Windows može da
/// odbije poruke; tada se Everything smatra nedostupnim.
/// </remarks>
public sealed class EverythingClient : IEverythingSearch, IDisposable
{
    private const uint IsDatabaseLoadedCommand = 401;
    private const uint SendTimeoutMilliseconds = 2000;
    private const uint StateTimeoutMilliseconds = 500;

    private static readonly string[] WindowClasses = ["EVERYTHING_TASKBAR_NOTIFICATION", "EVERYTHING_TASKBAR_NOTIFICATION_(1.5a)"];
    private static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(10);

    private readonly TimeSpan _replyTimeout;
    private readonly Lock _lock = new();
    private EverythingReplyWindow? _window;
    private bool _isDisposed;

    /// <param name="replyTimeout">Koliko se čeka odgovor (redosled po veličini bez brzog indeksa ume da traje).</param>
    public EverythingClient(TimeSpan? replyTimeout = null)
    {
        _replyTimeout = replyTimeout ?? DefaultReplyTimeout;
    }

    public EverythingState GetState()
    {
        var everything = FindEverythingWindow();
        if (everything == 0)
        {
            return EverythingState.Unavailable;
        }

        var sent = SendMessageTimeoutW(
            everything,
            WmUser,
            (nint)IsDatabaseLoadedCommand,
            0,
            SmtoBlock | SmtoAbortIfHung,
            StateTimeoutMilliseconds,
            out var loaded);
        if (sent == 0)
        {
            return EverythingState.Unavailable;
        }

        return loaded != 0 ? EverythingState.Ready : EverythingState.Loading;
    }

    public async Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var window = GetWindow();
        var (id, reply) = window.Expect();
        try
        {
            var request = EverythingQuery.BuildRequest(query, offset, count, unchecked((uint)window.Handle), id);

            // Slanje čeka da Everything primi poruku (najviše 2 s), pa ne ide na UI niti.
            await Task.Run(() => Send(request, window.Handle), cancellationToken).ConfigureAwait(false);
            var data = await reply.WaitAsync(_replyTimeout, cancellationToken).ConfigureAwait(false);
            return EverythingReply.Parse(data, query);
        }
        catch (TimeoutException exception)
        {
            throw new FileSearchUnavailableException("Everything nije odgovorio na vreme.", exception);
        }
        catch (FormatException exception)
        {
            throw new FileSearchUnavailableException("Everything je poslao neispravan odgovor.", exception);
        }
        finally
        {
            window.Forget(id);
        }
    }

    public void Dispose()
    {
        EverythingReplyWindow? window;
        lock (_lock)
        {
            _isDisposed = true;
            window = _window;
            _window = null;
        }

        window?.Dispose();
    }

    private static nint FindEverythingWindow()
    {
        foreach (var windowClass in WindowClasses)
        {
            var window = FindWindowW(windowClass, null);
            if (window != 0)
            {
                return window;
            }
        }

        return 0;
    }

    private static void Send(byte[] request, nint replyWindow)
    {
        var everything = FindEverythingWindow();
        if (everything == 0)
        {
            throw new FileSearchUnavailableException("Everything ne radi.");
        }

        var pinned = GCHandle.Alloc(request, GCHandleType.Pinned);
        try
        {
            var data = new CopyData
            {
                Data = EverythingQuery.CopyDataCommand,
                Size = request.Length,
                Pointer = pinned.AddrOfPinnedObject(),
            };

            var sent = SendMessageTimeoutW(everything, WmCopyData, replyWindow, ref data, SmtoBlock | SmtoAbortIfHung, SendTimeoutMilliseconds, out var accepted);
            if (sent == 0 || accepted == 0)
            {
                throw new FileSearchUnavailableException($"Everything nije primio upit (greška {Marshal.GetLastPInvokeError()}).");
            }
        }
        finally
        {
            pinned.Free();
        }
    }

    // Prozor za odgovore se pravi tek kad zatreba (plejer bez pretrage ne pravi nit ni prozor).
    private EverythingReplyWindow GetWindow()
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _window ??= new EverythingReplyWindow();
        }
    }
}
