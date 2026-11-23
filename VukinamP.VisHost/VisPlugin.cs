using System.Runtime.InteropServices;
using VukinamP.WinampVis;

namespace VukinamP.VisHost;

/// <summary>
/// Winamp vizualizacioni dodatak (vis.h): <c>winampVisGetHeader(hwndParent)</c> daje zaglavlje sa
/// <c>getModule(i)</c>, a modul je struktura <c>winampVisModule</c> sa poljima i funkcijama Config, Init, Render, Quit
/// (sve cdecl). Raspored strukture je za 32-bitni proces (pokazivač 4 bajta).
/// </summary>
internal sealed class VisPlugin
{
    // winampVisModule: description, hwndParent, hDllInstance, sRate, nCh, latencyMs, delayMs, spectrumNch,
    // waveformNch, spectrumData[2][576], waveformData[2][576], Config, Init, Render, Quit, userData.
    private const int ParentOffset = 4;
    private const int InstanceOffset = 8;
    private const int SampleRateOffset = 12;
    private const int ChannelsOffset = 16;
    private const int DelayOffset = 24;
    private const int SpectrumOffset = 36;
    private const int WaveformOffset = SpectrumOffset + (VisFrame.Samples * VisFrame.Channels);
    private const int ConfigOffset = WaveformOffset + (VisFrame.Samples * VisFrame.Channels);
    private const int InitOffset = ConfigOffset + 4;
    private const int RenderOffset = ConfigOffset + 8;
    private const int QuitOffset = ConfigOffset + 12;
    private const int HeaderDescriptionOffset = 4;
    private const int HeaderGetModuleOffset = 8;

    /// <summary>Frekvencija koju dodatak dobija (Winamp obično javlja 44,1 kHz).</summary>
    private const int ReportedSampleRate = 44_100;

    private readonly IntPtr _module;
    private readonly ModuleFunction _init;
    private readonly ModuleFunction _render;
    private readonly ModuleAction _quit;
    private readonly ModuleAction _config;

    private VisPlugin(IntPtr library, IntPtr module, string description)
    {
        Library = library;
        _module = module;
        Description = description;
        _config = Marshal.GetDelegateForFunctionPointer<ModuleAction>(Marshal.ReadIntPtr(module, ConfigOffset));
        _init = Marshal.GetDelegateForFunctionPointer<ModuleFunction>(Marshal.ReadIntPtr(module, InitOffset));
        _render = Marshal.GetDelegateForFunctionPointer<ModuleFunction>(Marshal.ReadIntPtr(module, RenderOffset));
        _quit = Marshal.GetDelegateForFunctionPointer<ModuleAction>(Marshal.ReadIntPtr(module, QuitOffset));
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetHeaderFunction(IntPtr hwndParent);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetModuleFunction(int index);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ModuleFunction(IntPtr module);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ModuleAction(IntPtr module);

    public IntPtr Library { get; }

    public string Description { get; }

    /// <summary>Koliko često dodatak želi Render (delayMs).</summary>
    public int DelayMilliseconds => Marshal.ReadInt32(_module, DelayOffset);

    /// <summary>Učitava dodatak i bira modul; dodatak tada već traži Wasabi servise od <paramref name="hwndParent"/>.</summary>
    /// <exception cref="InvalidOperationException">Fajl nije Winamp vizualizacioni dodatak ili modul ne postoji.</exception>
    public static VisPlugin Load(string path, int moduleIndex, IntPtr hwndParent)
    {
        var library = NativeLibrary.Load(path);
        if (!NativeLibrary.TryGetExport(library, "winampVisGetHeader", out var export))
        {
            throw new InvalidOperationException($"'{path}' nije Winamp vizualizacioni dodatak (nema winampVisGetHeader).");
        }

        var header = Marshal.GetDelegateForFunctionPointer<GetHeaderFunction>(export)(hwndParent);
        if (header == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Dodatak '{path}' nije dao zaglavlje.");
        }

        var getModule = Marshal.GetDelegateForFunctionPointer<GetModuleFunction>(Marshal.ReadIntPtr(header, HeaderGetModuleOffset));
        var module = getModule(moduleIndex);
        if (module == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Dodatak '{path}' nema modul {moduleIndex}.");
        }

        var description = Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(module)) ?? Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(header, HeaderDescriptionOffset)) ?? path;
        Marshal.WriteIntPtr(module, ParentOffset, hwndParent);
        Marshal.WriteIntPtr(module, InstanceOffset, library);
        Marshal.WriteInt32(module, SampleRateOffset, ReportedSampleRate);
        Marshal.WriteInt32(module, ChannelsOffset, VisFrame.Channels);
        return new VisPlugin(library, module, description);
    }

    /// <summary>Pokreće dodatak (pravi svoj prozor); 0 je uspeh.</summary>
    public int Init() => _init(_module);

    /// <summary>Upisuje zvuk u modul i crta sličicu; vraća false kad dodatak traži da se ugasi.</summary>
    public bool Render(VisFrame frame)
    {
        Marshal.Copy(frame.Spectrum, 0, _module + SpectrumOffset, frame.Spectrum.Length);
        Marshal.Copy(frame.Waveform, 0, _module + WaveformOffset, frame.Waveform.Length);
        return _render(_module) == 0;
    }

    public void Quit() => _quit(_module);

    /// <summary>Prozor podešavanja dodatka (Winamp: Configure plug-in); vraća se kad ga korisnik zatvori.</summary>
    public void Configure() => _config(_module);
}
