using System.Runtime.InteropServices;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// GDI crtanje slike: piksele iz memorije razvlači u prozor bez pravljenja Bitmap-a za svaku sliku, a za pretapanje
/// (crossfade) crta poluprovidnu sliku preko druge (<c>AlphaBlend</c>).
/// </summary>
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

    /// <summary>AC_SRC_OVER: izvor preko odredišta.</summary>
    public const byte AlphaSourceOver = 0;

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

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint hdc);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint CreateDIBSection(nint hdc, in BitmapInfoHeader info, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial nint SelectObject(nint hdc, nint gdiObject);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint gdiObject);

    [LibraryImport("msimg32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AlphaBlend(
        nint destination,
        int destinationX,
        int destinationY,
        int destinationWidth,
        int destinationHeight,
        nint source,
        int sourceX,
        int sourceY,
        int sourceWidth,
        int sourceHeight,
        BlendFunction blend);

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

    /// <summary>BLENDFUNCTION: ista providnost za celu sliku (bez providnosti po pikselu).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    /// <summary>Zaglavlje 32-bitne slike odozgo nadole.</summary>
    public static BitmapInfoHeader CreateHeader(int width, int height) => new()
    {
        Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
        Width = width,
        Height = -height,
        Planes = 1,
        BitCount = BitsPerPixel,
        Compression = BiRgb,
    };
}
