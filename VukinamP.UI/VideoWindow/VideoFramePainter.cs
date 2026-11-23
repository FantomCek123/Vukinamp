using System.Runtime.InteropServices;
using VukinamP.Video.Frames;
using Native = VukinamP.UI.VideoWindow.VideoWindowNativeMethods;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Crta sliku dekodera na GDI površinu: punu preko <c>StretchDIBits</c> (HALFTONE), a poluprovidnu (stara slika pri
/// crossfade-u) preko <c>AlphaBlend</c>, za koji slika mora prvo da se kopira u DIB sekciju; sekcija se pravi ponovo
/// samo kad se promeni veličina slike.
/// </summary>
internal sealed class VideoFramePainter : IDisposable
{
    private const byte Opaque = 255;

    private nint _memoryDc;
    private nint _section;
    private nint _previousObject;
    private nint _bits;
    private Size _sectionSize;

    public static unsafe void Draw(nint hdc, VideoFrame frame, Rectangle target)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var header = Native.CreateHeader(frame.Width, frame.Height);
        _ = Native.SetStretchBltMode(hdc, Native.StretchHalftone);
        _ = Native.SetBrushOrgEx(hdc, 0, 0, 0);
        fixed (byte* bits = frame.Pixels)
        {
            _ = Native.StretchDIBits(
                hdc,
                target.X,
                target.Y,
                target.Width,
                target.Height,
                0,
                0,
                frame.Width,
                frame.Height,
                bits,
                in header,
                Native.DibRgbColors,
                Native.SourceCopy);
        }
    }

    /// <summary>Crta sliku sa neprozirnošću <paramref name="opacity"/> (0–1) preko onoga što je već nacrtano.</summary>
    public void DrawBlended(nint hdc, VideoFrame frame, Rectangle target, double opacity)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * Opaque);
        if (alpha == 0 || target.Width <= 0 || target.Height <= 0)
        {
            return;
        }

        if (alpha == Opaque)
        {
            Draw(hdc, frame, target);
            return;
        }

        if (!EnsureSection(hdc, new Size(frame.Width, frame.Height)))
        {
            return;
        }

        Marshal.Copy(frame.Pixels, 0, _bits, frame.Stride * frame.Height);
        var blend = new Native.BlendFunction
        {
            BlendOp = Native.AlphaSourceOver,
            SourceConstantAlpha = alpha,
        };
        _ = Native.AlphaBlend(hdc, target.X, target.Y, target.Width, target.Height, _memoryDc, 0, 0, frame.Width, frame.Height, blend);
    }

    public void Dispose() => Release();

    private bool EnsureSection(nint hdc, Size size)
    {
        if (_section != 0 && size == _sectionSize)
        {
            return true;
        }

        Release();
        _memoryDc = Native.CreateCompatibleDC(hdc);
        if (_memoryDc == 0)
        {
            return false;
        }

        var header = Native.CreateHeader(size.Width, size.Height);
        _section = Native.CreateDIBSection(hdc, in header, Native.DibRgbColors, out _bits, 0, 0);
        if (_section == 0 || _bits == 0)
        {
            Release();
            return false;
        }

        _previousObject = Native.SelectObject(_memoryDc, _section);
        _sectionSize = size;
        return true;
    }

    private void Release()
    {
        if (_memoryDc != 0 && _previousObject != 0)
        {
            _ = Native.SelectObject(_memoryDc, _previousObject);
        }

        if (_section != 0)
        {
            _ = Native.DeleteObject(_section);
        }

        if (_memoryDc != 0)
        {
            _ = Native.DeleteDC(_memoryDc);
        }

        _memoryDc = 0;
        _section = 0;
        _previousObject = 0;
        _bits = 0;
        _sectionSize = Size.Empty;
    }
}
