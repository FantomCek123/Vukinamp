using System.Runtime.InteropServices;

namespace VukinamP.UI.Windows;

/// <summary>Čitanje i upis pravougaonika iz poruke WM_MOVING (lParam pokazuje na RECT koji Windows tek primenjuje).</summary>
internal static class MovingRect
{
    /// <summary>WM_MOVING: prozor se vuče; izmenjen RECT u lParam menja mesto na koje ide.</summary>
    public const int WmMoving = 0x0216;

    public static Rectangle Read(IntPtr lParam)
    {
        var rect = Marshal.PtrToStructure<NativeRect>(lParam);
        return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    public static void Write(IntPtr lParam, Rectangle bounds) =>
        Marshal.StructureToPtr(new NativeRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom), lParam, fDeleteOld: false);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeRect(int Left, int Top, int Right, int Bottom);
}
