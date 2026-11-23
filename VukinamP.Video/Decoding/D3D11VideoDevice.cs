using System.Runtime.InteropServices;

namespace VukinamP.Video.Decoding;

/// <summary>
/// Direct3D 11 uređaj sa podrškom za video i DXGI menadžer preko koga ga Media Foundation koristi za hardversko
/// dekodovanje (DXVA) i pretvaranje boja na grafičkoj karti. Zatvara se posle čitača koji ga koristi.
/// </summary>
internal sealed class D3D11VideoDevice : IDisposable
{
    private nint _device;
    private nint _context;
    private object? _deviceObject;

    private D3D11VideoDevice(nint device, nint context, object deviceObject, IMFDXGIDeviceManager manager)
    {
        _device = device;
        _context = context;
        _deviceObject = deviceObject;
        Manager = manager;
    }

    public IMFDXGIDeviceManager Manager { get; }

    /// <summary>Pravi uređaj; <see langword="null"/> kad grafička karta ili drajver to ne podržavaju (npr. udaljena sesija).</summary>
    public static D3D11VideoDevice? TryCreate(out Exception? failure)
    {
        failure = null;
        nint device = 0;
        nint context = 0;
        object? deviceObject = null;
        try
        {
            var result = VideoNativeMethods.D3D11CreateDevice(
                adapter: 0,
                VideoNativeMethods.DriverTypeHardware,
                software: 0,
                VideoNativeMethods.CreateDeviceFlags,
                featureLevels: 0,
                featureLevelCount: 0,
                VideoNativeMethods.D3D11SdkVersion,
                out device,
                out _,
                out context);
            Marshal.ThrowExceptionForHR(result);

            // Dekoder i čitač koriste uređaj sa svojih niti.
            deviceObject = Marshal.GetObjectForIUnknown(device);
            if (deviceObject is ID3D10Multithread multithread)
            {
                multithread.SetMultithreadProtected(1);
            }

            VideoNativeMethods.MFCreateDXGIDeviceManager(out var resetToken, out var manager);
            manager.ResetDevice(deviceObject, resetToken);
            return new D3D11VideoDevice(device, context, deviceObject, manager);
        }
        catch (Exception exception) when (exception is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
        {
            failure = exception;
            Release(ref deviceObject);
            ReleasePointer(ref context);
            ReleasePointer(ref device);
            return null;
        }
    }

    public void Dispose()
    {
        if (Marshal.IsComObject(Manager))
        {
            Marshal.ReleaseComObject(Manager);
        }

        Release(ref _deviceObject);
        ReleasePointer(ref _context);
        ReleasePointer(ref _device);
    }

    private static void Release(ref object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }

        comObject = null;
    }

    private static void ReleasePointer(ref nint pointer)
    {
        if (pointer != 0)
        {
            Marshal.Release(pointer);
            pointer = 0;
        }
    }
}
