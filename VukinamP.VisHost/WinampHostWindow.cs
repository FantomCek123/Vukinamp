using System.Runtime.InteropServices;
using VukinamP.WinampVis;

namespace VukinamP.VisHost;

/// <summary>
/// Nevidljiv prozor koji dodatak vidi kao glavni Winamp prozor (<c>hwndParent</c>): odgovara na IPC poruke
/// (WM_WA_IPC) koje dodaci šalju (verzija, folderi, naziv pesme, stanje, ugrađeni prozor, Wasabi servisi), a komande
/// plejera koje dodatak šalje Winampu (WM_COMMAND, npr. MilkDrop tasteri) prosleđuje VukinamP-u.
/// </summary>
internal sealed class WinampHostWindow : NativeWindow, IDisposable
{
    /// <summary>Verzija koju dodaci dobijaju (Winamp 5.9.2; MilkDrop 2 i AVS traže bar 5.5).</summary>
    public const int Version = 0x5092;

    public const string VersionText = "5.9.2";

    public const int BuildNumber = 10042;

    // WM_WA_IPC kodovi iz Winamp SDK (wa_ipc.h).
    private const int IpcGetVersion = 0;
    private const int IpcIsPlaying = 104;
    private const int IpcGetOutputTime = 105;
    private const int IpcGetListLength = 124;
    private const int IpcGetListPosition = 125;
    private const int IpcGetPlaylistFile = 211;
    private const int IpcGetPlaylistTitle = 212;
    private const int IpcGetPlaylistTitleW = 213;
    private const int IpcGetPlaylistFileW = 214;
    private const int IpcGetIniFile = 334;
    private const int IpcGetIniDirectory = 335;
    private const int IpcGetPluginDirectory = 336;
    private const int IpcGetEmbedInterface = 505;
    private const int IpcSetVisWindow = 611;
    private const int IpcGetIniFileW = 1334;
    private const int IpcGetIniDirectoryW = 1335;
    private const int IpcGetPluginDirectoryW = 1336;
    private const int IpcGetRandomFunction = 3015;
    private const int IpcGetApiService = 3025;
    private const int IpcGetD3dx9 = 3044;

    private const int CommandMask = 0xFFFF;
    private const int MillisecondsPerSecond = 1000;

    private readonly WasabiServices _wasabi;
    private readonly VisSharedMemory? _memory;
    private readonly VisFrame _frame;
    private readonly EmbedFunction _embed;
    private readonly IntPtr _embedPointer;
    private readonly List<EmbedFrame> _frames = [];
    private readonly IntPtr _iniFile;
    private readonly IntPtr _iniDirectory;
    private readonly IntPtr _pluginDirectory;
    private readonly IntPtr _iniFileW;
    private readonly IntPtr _iniDirectoryW;
    private readonly IntPtr _pluginDirectoryW;
    private IntPtr _title;
    private IntPtr _titleW;
    private string _shownTitle = string.Empty;

    public WinampHostWindow(string winampDirectory, string settingsDirectory, VisSharedMemory? memory, VisFrame frame)
    {
        _memory = memory;
        _frame = frame;
        CreateHandle(new CreateParams { Caption = "Winamp " + VersionText });

        var iniFile = Path.Combine(settingsDirectory, "winamp.ini");
        var pluginDirectory = Path.Combine(winampDirectory, WinampVisPlugins.PluginsFolder);
        Directory.CreateDirectory(Path.Combine(settingsDirectory, WinampVisPlugins.PluginsFolder));
        _iniFile = Marshal.StringToHGlobalAnsi(iniFile);
        _iniDirectory = Marshal.StringToHGlobalAnsi(settingsDirectory);
        _pluginDirectory = Marshal.StringToHGlobalAnsi(pluginDirectory);
        _iniFileW = Marshal.StringToHGlobalUni(iniFile);
        _iniDirectoryW = Marshal.StringToHGlobalUni(settingsDirectory);
        _pluginDirectoryW = Marshal.StringToHGlobalUni(pluginDirectory);
        UpdateTitle();

        _wasabi = new WasabiServices(winampDirectory, settingsDirectory);
        _embed = Embed;
        _embedPointer = Marshal.GetFunctionPointerForDelegate(_embed);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr EmbedFunction(IntPtr state);

    /// <summary>Korisnik je zatvorio ugrađeni prozor dodatka (krstić).</summary>
    public event EventHandler? FrameClosed;

    /// <summary>Prozor u koji dodatak crta (IPC_SETVISWND), ako ga je javio.</summary>
    public IntPtr VisWindow { get; private set; }

    /// <summary>Posle nove sličice: osvežava naziv pesme za dodatak.</summary>
    public void UpdateTitle()
    {
        var title = _frame.Title.Length == 0 ? "VukinamP" : _frame.Title;
        if (string.Equals(title, _shownTitle, StringComparison.Ordinal) && _title != IntPtr.Zero)
        {
            return;
        }

        Marshal.FreeHGlobal(_title);
        Marshal.FreeHGlobal(_titleW);
        _title = Marshal.StringToHGlobalAnsi(title);
        _titleW = Marshal.StringToHGlobalUni(title);
        _shownTitle = title;
    }

    /// <summary>Dodatak se gasi: zatvaranje okvira posle ovoga nije korisnikovo.</summary>
    public void BeginQuit()
    {
        foreach (var frame in _frames)
        {
            frame.BeginQuit();
        }
    }

    public void Dispose()
    {
        foreach (var frame in _frames.ToArray())
        {
            if (!frame.IsDisposed)
            {
                frame.BeginQuit();
                frame.Dispose();
            }
        }

        DestroyHandle();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_USER)
        {
            m.Result = HandleIpc(m.WParam, m.LParam.ToInt32());
            return;
        }

        if (m.Msg == NativeMethods.WM_COMMAND)
        {
            var command = m.WParam.ToInt32() & CommandMask;
            if (WinampCommands.IsPlayerCommand(command))
            {
                _memory?.PostCommand(command);
            }

            m.Result = IntPtr.Zero;
            return;
        }

        base.WndProc(ref m);
    }

    private IntPtr HandleIpc(IntPtr wParam, int code)
    {
        switch (code)
        {
            case IpcGetVersion:
                return Version;
            case IpcIsPlaying:
                return _frame.PlayState;
            case IpcGetOutputTime:
                return wParam.ToInt32() switch
                {
                    0 => _frame.PositionMilliseconds,
                    1 => _frame.LengthMilliseconds / MillisecondsPerSecond,
                    _ => _frame.LengthMilliseconds,
                };
            case IpcGetListLength:
                return 1;
            case IpcGetListPosition:
                return 0;
            case IpcGetPlaylistFile:
            case IpcGetPlaylistTitle:
                return _title;
            case IpcGetPlaylistTitleW:
            case IpcGetPlaylistFileW:
                return _titleW;
            case IpcGetIniFile:
                return _iniFile;
            case IpcGetIniDirectory:
                return _iniDirectory;
            case IpcGetPluginDirectory:
                return _pluginDirectory;
            case IpcGetIniFileW:
                return _iniFileW;
            case IpcGetIniDirectoryW:
                return _iniDirectoryW;
            case IpcGetPluginDirectoryW:
                return _pluginDirectoryW;
            case IpcGetEmbedInterface:
                // Sa embedWindowState* u wParam vraća se prozor, bez njega funkcija koja ga pravi.
                return wParam == IntPtr.Zero ? _embedPointer : Embed(wParam);
            case IpcSetVisWindow:
                VisWindow = wParam;
                return IntPtr.Zero;
            case IpcGetApiService:
                return _wasabi.Service;
            case IpcGetRandomFunction: // Nema: dodatak koristi svoj rand (provera "randfunc != 0").
            case IpcGetD3dx9:          // Nema: dodatak sam učitava d3dx9_36...24.
            default:
                return IntPtr.Zero;
        }
    }

    // embedWindowState: HWND me; int flags; RECT r; void* user_ptr; intptr_t extra_data[64].
    private IntPtr Embed(IntPtr state)
    {
        var frame = new EmbedFrame(state);
        frame.CloseRequested += (_, _) => FrameClosed?.Invoke(this, EventArgs.Empty);
        frame.FormClosed += (_, _) => _frames.Remove(frame);
        _frames.Add(frame);
        frame.Show();
        HostLog.Write($"Ugrađeni prozor {frame.Bounds}.");
        return frame.Handle;
    }
}
