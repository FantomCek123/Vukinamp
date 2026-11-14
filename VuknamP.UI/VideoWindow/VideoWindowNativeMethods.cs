using System.Runtime.InteropServices;

namespace VuknamP.UI.VideoWindow;

/// <summary>GDI crtanje slike: piksele iz memorije razvlači u prozor bez pravljenja Bitmap-a za svaku sliku.</summary>
internal static partial class VideoWindowNativeMethods
{
    /// <summary>BI_RGB: nekompresovani pikseli.</summary>
    public const uint BiRgb = 0;

    /// <summary>DIB_RGB_COLORS.</summary>
    public const uint DibRgbColors = 0;

    /// <summary>SRCCOPY.</summary>
    public const uint SourceCopy = 0x00CC0020;

    /// <summary>HALFTONE: usrednjavanje piksela pri smanjenju (bez nazubljenih ivica).</summary>
    public const int StretchHalftone = 4;

    public const ushort BitsPerPixel = 32;

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static unsafe partial int StretchDIBits(
        nint hdc,
        int destinationX,
        int destinationY,
        int destinationWidth,
        int destinationHeight,
        int sourceX,
        int sourceY,
        int sourceWidth,
        int sourceHeight,
        void* bits,
        in BitmapInfoHeader info,
        uint usage,
        uint rasterOperation);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int SetStretchBltMode(nint hdc, int mode);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetBrushOrgEx(nint hdc, int x, int y, nint previous);

    /// <summary>BITMAPINFOHEADER; negativna visina znači sliku odozgo (kao što je dekoder daje).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ColorsUsed;
        public uint ColorsImportant;
    }
}
