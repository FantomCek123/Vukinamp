using System.Runtime.InteropServices;

namespace VukinamP.Video.Decoding;

/// <summary>
/// COM interfejsi i funkcije za sliku kojih nema u NAudio-u: 2D bafer (red po red sa korakom), DXGI menadžer uređaja
/// za Media Foundation i Direct3D 11 uređaj za hardversko dekodovanje.
/// </summary>
internal static partial class VideoNativeMethods
{
    /// <summary>D3D_DRIVER_TYPE_HARDWARE.</summary>
    public const int DriverTypeHardware = 1;

    /// <summary>D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_VIDEO_SUPPORT.</summary>
    public const uint CreateDeviceFlags = 0x20 | 0x800;

    /// <summary>D3D11_SDK_VERSION.</summary>
    public const uint D3D11SdkVersion = 7;

    /// <summary>VT_I8 u PROPVARIANT-u (pozicija za premotavanje).</summary>
    public const short VariantTypeInt64 = 20;

    /// <summary>Veličina PROPVARIANT-a na 64-bitnom i 32-bitnom Windowsu je najviše 24 bajta.</summary>
    public const int PropVariantSize = 24;

    /// <summary>Pomak vrednosti u PROPVARIANT-u (posle tipa i rezervisanih polja).</summary>
    public const int PropVariantValueOffset = 8;

    [LibraryImport("d3d11.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int D3D11CreateDevice(
        nint adapter,
        int driverType,
        nint software,
        uint flags,
        nint featureLevels,
        uint featureLevelCount,
        uint sdkVersion,
        out nint device,
        out int featureLevel,
        out nint immediateContext);

    [DllImport("mfplat.dll", ExactSpelling = true, PreserveSig = false)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
#pragma warning disable SYSLIB1054 // Klasičan COM interop (RCW za IMFDXGIDeviceManager), kao NAudio; LibraryImport ga ne pravi.
    public static extern void MFCreateDXGIDeviceManager(out uint resetToken, out IMFDXGIDeviceManager deviceManager);
#pragma warning restore SYSLIB1054

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int PropVariantClear(nint propVariant);
}

/// <summary>IMF2DBuffer: zaključava sliku kao niz redova sa korakom (pitch), i kad je bafer na grafičkoj karti.</summary>
[ComImport]
[Guid("7DC9D5F9-9ED9-44ec-9BBF-0600BB589FBB")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMF2DBuffer
{
    void Lock2D(out nint scanline0, out int pitch);

    void Unlock2D();

    void GetScanline0AndPitch(out nint scanline0, out int pitch);

    void IsContiguousFormat([MarshalAs(UnmanagedType.Bool)] out bool isContiguous);

    void GetContiguousLength(out int length);

    void ContiguousCopyTo(nint destination, int destinationLength);

    void ContiguousCopyFrom(nint source, int sourceLength);
}

/// <summary>IMFDXGIDeviceManager: deli Direct3D 11 uređaj sa dekoderom Media Foundation-a.</summary>
[ComImport]
[Guid("eb533d5d-2db6-40f8-97a9-494692014f07")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFDXGIDeviceManager
{
    void CloseDeviceHandle(nint device);

    void GetVideoService(nint device, in Guid interfaceId, out nint service);

    void LockDevice(nint device, in Guid interfaceId, out nint unknownDevice, [MarshalAs(UnmanagedType.Bool)] bool block);

    void OpenDeviceHandle(out nint device);

    void ResetDevice([MarshalAs(UnmanagedType.IUnknown)] object device, uint resetToken);

    void TestDevice(nint device);

    void UnlockDevice(nint device, [MarshalAs(UnmanagedType.Bool)] bool saveState);
}

/// <summary>ID3D10Multithread: Direct3D uređaj koji koristi više niti (dekoder i čitač) mora da bude zaštićen.</summary>
[ComImport]
[Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ID3D10Multithread
{
    [PreserveSig]
    void Enter();

    [PreserveSig]
    void Leave();

    [PreserveSig]
    int SetMultithreadProtected(int protect);

    [PreserveSig]
    int GetMultithreadProtected();
}
