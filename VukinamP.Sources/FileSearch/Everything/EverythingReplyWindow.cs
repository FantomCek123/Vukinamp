using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using static VukinamP.Sources.FileSearch.Everything.EverythingNativeMethods;

namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>
/// Nevidljiv prozor samo za poruke, na svojoj niti, koji prima odgovore programa Everything (WM_COPYDATA). Svaki upit
/// dobija svoju oznaku, a Everything je vraća u odgovoru, pa odgovor stiže pravom čekaču; odgovor bez čekača (stigao
/// posle isteka vremena ili od drugog procesa) se odbacuje.
/// </summary>
internal sealed class EverythingReplyWindow : IDisposable
{
    private const string ClassName = "VukinamP.EverythingReply";

    /// <summary>Najveći odgovor koji se prihvata (stranica liste je par stotina stavki, desetine KB).</summary>
    private const int MaxReplySize = 64 * 1024 * 1024;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    // Delegat mora da živi koliko i klasa prozora; prozori se nalaze po ručki.
    private static readonly WindowProcedure Procedure = OnMessage;
    private static readonly ConcurrentDictionary<nint, EverythingReplyWindow> Windows = new();
    private static readonly Lazy<int> Registration = new(RegisterClass, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly ConcurrentDictionary<uint, TaskCompletionSource<byte[]>> _pending = new();
    private readonly ManualResetEventSlim _started = new();
    private readonly Thread _thread;
    private int _nextId;
    private int _error;

    /// <exception cref="FileSearchUnavailableException">Prozor ne može da se napravi.</exception>
    public EverythingReplyWindow()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Everything IPC" };
        _thread.Start();
        if (!_started.Wait(StartTimeout) || Handle == 0)
        {
            throw new FileSearchUnavailableException(
                "Prozor za odgovore programa Everything nije napravljen.",
                new Win32Exception(_error));
        }
    }

    /// <summary>Ručka prozora; Everything je dobija u upitu.</summary>
    public nint Handle { get; private set; }

    /// <summary>Nova oznaka upita i zadatak koji se završava kad stigne odgovor sa tom oznakom.</summary>
    public (uint Id, Task<byte[]> Reply) Expect()
    {
        var id = unchecked((uint)Interlocked.Increment(ref _nextId));
        var completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = completion;
        return (id, completion.Task);
    }

    /// <summary>Upit više nikog ne zanima (gotov, istekao, prekinut).</summary>
    public void Forget(uint id) => _pending.TryRemove(id, out _);

    public void Dispose()
    {
        if (Handle != 0)
        {
            PostMessageW(Handle, WmClose, 0, 0);
        }

        _thread.Join(StopTimeout);
        foreach (var id in _pending.Keys)
        {
            if (_pending.TryRemove(id, out var completion))
            {
                completion.TrySetCanceled();
            }
        }

        _started.Dispose();
    }

    private static int RegisterClass()
    {
        var windowClass = new WindowClass
        {
            Size = (uint)Marshal.SizeOf<WindowClass>(),
            Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
            Instance = GetModuleHandleW(null),
            ClassName = ClassName,
        };

        return RegisterClassExW(ref windowClass) != 0 ? 0 : Marshal.GetLastPInvokeError();
    }

    private static nint OnMessage(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WmCopyData when Windows.TryGetValue(window, out var owner):
                owner.Receive(lParam);
                return 1;
            case WmDestroy:
                PostQuitMessage(0);
                return 0;
            default:
                return DefWindowProcW(window, message, wParam, lParam);
        }
    }

    private void Run()
    {
        try
        {
            _error = Registration.Value;
            var handle = CreateWindowExW(0, ClassName, string.Empty, 0, 0, 0, 0, 0, MessageOnlyParent, 0, GetModuleHandleW(null), 0);
            if (handle == 0)
            {
                _error = Marshal.GetLastPInvokeError();
                return;
            }

            Windows[handle] = this;
            Handle = handle;
        }
        finally
        {
            _started.Set();
        }

        while (GetMessageW(out var message, 0, 0, 0) > 0)
        {
            TranslateMessage(ref message);
            DispatchMessageW(ref message);
        }

        Windows.TryRemove(Handle, out _);
    }

    // Podaci važe samo dok traje poruka, pa se odmah kopiraju.
    private void Receive(nint lParam)
    {
        var data = Marshal.PtrToStructure<CopyData>(lParam);
        if (!_pending.TryRemove(unchecked((uint)data.Data), out var completion))
        {
            return;
        }

        if (data.Size is < 0 or > MaxReplySize || (data.Size > 0 && data.Pointer == 0))
        {
            completion.TrySetException(new FormatException("Odgovor programa Everything ima neispravnu veličinu."));
            return;
        }

        var bytes = new byte[data.Size];
        if (data.Size > 0)
        {
            Marshal.Copy(data.Pointer, bytes, 0, data.Size);
        }

        completion.TrySetResult(bytes);
    }
}
