using System.Runtime.InteropServices;

namespace VukinamP.VisHost;

/// <summary>Windows funkcije koje pomoćni program koristi.</summary>
internal static class NativeMethods
{
    public const int WM_USER = 0x0400;
    public const int WM_COMMAND = 0x0111;
    public const int WM_PARENTNOTIFY = 0x0210;
    public const int WM_CREATE = 0x0001;

    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int LoadStringW(IntPtr instance, uint id, IntPtr buffer, int maxLength);

    [DllImport("user32.dll", CharSet = CharSet.Ansi, BestFitMapping = false)]
    public static extern int LoadStringA(IntPtr instance, uint id, IntPtr buffer, int maxLength);

    [DllImport("user32.dll")]
    public static extern IntPtr CreateDialogParamW(IntPtr instance, IntPtr template, IntPtr parent, IntPtr dialogProc, IntPtr initParam);

    [DllImport("user32.dll")]
    public static extern IntPtr DialogBoxParamW(IntPtr instance, IntPtr template, IntPtr parent, IntPtr dialogProc, IntPtr initParam);

    [DllImport("user32.dll")]
    public static extern IntPtr LoadMenuW(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    public static extern IntPtr LoadAcceleratorsW(IntPtr instance, IntPtr name);

    [DllImport("kernel32.dll")]
    public static extern IntPtr GetModuleHandleW(IntPtr name);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr GetParent(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool MoveWindow(IntPtr hwnd, int x, int y, int width, int height, [MarshalAs(UnmanagedType.Bool)] bool repaint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hwnd);
}
