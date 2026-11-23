using System.Runtime.InteropServices;

namespace VukinamP.UI.Power;

/// <summary><see cref="IExecutionState"/> preko <c>SetThreadExecutionState</c>.</summary>
public sealed partial class WindowsExecutionState : IExecutionState
{
    // ES_CONTINUOUS: stanje važi dok se ne promeni; ES_SYSTEM_REQUIRED: bez spavanja (ekran nije uključen u zahtev).
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;

    public static WindowsExecutionState Instance { get; } = new();

    public void SetKeepSystemAwake(bool keepAwake)
    {
        // Neuspeh (vraća 0) samo znači da Windows radi po svojim podešavanjima; plejer radi dalje.
        _ = SetThreadExecutionState(keepAwake ? EsContinuous | EsSystemRequired : EsContinuous);
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint SetThreadExecutionState(uint flags);
}
