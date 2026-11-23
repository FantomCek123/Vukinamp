using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VukinamP.UI.Instances;

internal static class NativeMethods
{
    /// <summary>Id procesa koji je napravio pipe (prva instanca), sa strane klijenta.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

    /// <summary>
    /// Dozvoljava procesu <paramref name="processId"/> da izdigne svoj prozor. Windows to dozvoljava samo procesu
    /// koji korisnik upravo koristi (ovde druga instanca, koju je korisnik pokrenuo), pa ona dozvolu predaje prvoj.
    /// </summary>
    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AllowSetForegroundWindow(uint processId);
}
