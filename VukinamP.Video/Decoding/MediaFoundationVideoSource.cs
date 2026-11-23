using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.MediaFoundation;
using VukinamP.Core.Media;
using VukinamP.Video.Frames;

namespace VukinamP.Video.Decoding;

/// <summary>
/// Slika iz lokalnog fajla preko Media Foundation čitača izvora (MP4 i ostali formati koje Windows čita). Izlaz je
/// uvek RGB32 (BGRX), red po red odozgo; čitač sam ubacuje dekoder i pretvarač boja.
/// </summary>
/// <remarks>
/// <para>
/// Hardversko dekodovanje: čitač dobija Direct3D 11 uređaj (<see cref="D3D11VideoDevice"/>) i napredni video procesor,
/// pa dekodovanje i pretvaranje boja idu na grafičkoj karti, a gotova slika se kopira u memoriju. Ako uređaj ne može
/// da se napravi ili čitač sa njim ne uspe, slika se otvara ponovo, softverski.
/// </para>
/// <para>
/// Zvučni zapis istog fajla se ovde ne čita (isključen je); zvuk ide kroz audio engine, koji je i sat za sliku.
/// Metode posle otvaranja koristi jedna nit u isto vreme.
/// </para>
/// </remarks>
public sealed partial class MediaFoundationVideoSource : IVideoFrameSource
{
    // Posebni indeksi zapisa čitača izvora (MF_SOURCE_READER_*).
    private const int FirstVideoStream = unchecked((int)0xFFFFFFFC);
    private const int AllStreams = unchecked((int)0xFFFFFFFE);
    private const int MediaSourceIndex = unchecked((int)0xFFFFFFFF);

    // MF_SOURCE_READER_FLAG.
    private const int FlagEndOfStream = 0x2;
    private const int FlagCurrentMediaTypeChanged = 0x20;

    // HRESULT-ovi.
    private const int ErrorFileNotFound = unchecked((int)0x80070002);
    private const int ErrorPathNotFound = unchecked((int)0x80070003);
    private const int MfInvalidStreamNumber = unchecked((int)0xC00D36B3);
    private const int MfUnsupportedByteStreamType = unchecked((int)0xC00D36C4);
    private const int MfInvalidMediaType = unchecked((int)0xC00D36B4);
    private const int MfTopologyCodecNotFound = unchecked((int)0xC00D5212);
    private const int MfNoMoreTypes = unchecked((int)0xC00D36B9);

    private const int BytesPerPixel = VideoFrame.BytesPerPixel;
    private const int HighWordShift = 32;
    private const long LowWordMask = 0xFFFFFFFF;

    /// <summary>Trajanje slike kad ga ni uzorak ni broj slika u sekundi ne kažu.</summary>
    private static readonly TimeSpan FallbackFrameDuration = TimeSpan.FromSeconds(1.0 / 30);

    private static int _isHardwareFailureLogged;

    private readonly IMFSourceReader _reader;
    private readonly D3D11VideoDevice? _device;
    private readonly Guid _subtype;
    private readonly TimeSpan _duration;
    private int _width;
    private int _height;
    private int _defaultStride;
    private double _frameRate;
    private double _pixelAspectRatio = 1;
    private bool _isDisposed;

    private MediaFoundationVideoSource(IMFSourceReader reader, D3D11VideoDevice? device, Guid subtype)
    {
        _reader = reader;
        _device = device;
        _subtype = subtype;
        ReadCurrentType();
        _duration = ReadDuration();
        Info = CreateInfo();
    }

    public VideoStreamInfo Info { get; private set; }

    /// <summary>
    /// Otvara video zapis fajla; <see langword="null"/> kad fajl nema sliku. Sporo, pa van UI niti.
    /// </summary>
    /// <exception cref="VideoOpenException">Fajl ne postoji ili slika ne može da se dekoduje.</exception>
    public static MediaFoundationVideoSource? TryOpen(string path, VideoSourceOptions options, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(options);
        logger ??= NullLogger.Instance;

        if (!File.Exists(path))
        {
            throw new VideoOpenException(path, MediaOpenError.NotFound);
        }

        MediaFoundationApi.Startup();

        if (options.UseHardwareDecoding)
        {
            var device = D3D11VideoDevice.TryCreate(out var failure);
            if (device is null)
            {
                LogHardwareFailureOnce(logger, path, failure);
            }
            else
            {
                try
                {
                    return Open(path, device);
                }
                catch (VideoOpenException exception) when (exception.Error != MediaOpenError.NotFound)
                {
                    // Neki drajveri ne prihvataju izlaz u RGB32 na grafičkoj karti; procesor to uvek ume.
                    LogHardwareFailureOnce(logger, path, exception);
                }
            }
        }

        return Open(path, device: null);
    }

    public VideoReadResult ReadFrame(TimeSpan discardBefore, VideoFramePool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        while (true)
        {
            _reader.ReadSample(FirstVideoStream, 0, out _, out var flags, out var timestamp, out var sample);
            try
            {
                var flagBits = (int)flags;
                if ((flagBits & FlagCurrentMediaTypeChanged) != 0)
                {
                    ReadCurrentType();
                    Info = CreateInfo();
                }

                if ((flagBits & FlagEndOfStream) != 0)
                {
                    return VideoReadResult.EndOfStream;
                }

                // Bez uzorka (praznina u zapisu): čita se dalje.
                if (sample is null)
                {
                    continue;
                }

                // Vreme Media Foundation-a je u jedinicama od 100 ns, kao TimeSpan.
                var start = TimeSpan.FromTicks((long)timestamp);
                var duration = GetDuration(sample);
                var end = start + duration;
                if (end <= discardBefore)
                {
                    return VideoReadResult.Skipped(start, end);
                }

                return VideoReadResult.FromFrame(CopyFrame(sample, start, duration, pool));
            }
            finally
            {
                // Uzorak sa grafičke karte se odmah vraća dekoderu, inače dekoder stane kad mu ponestane površina.
                if (sample is not null)
                {
                    Marshal.ReleaseComObject(sample);
                }
            }
        }
    }

    public void Seek(TimeSpan position)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var variant = Marshal.AllocHGlobal(VideoNativeMethods.PropVariantSize);
        try
        {
            for (var offset = 0; offset < VideoNativeMethods.PropVariantSize; offset += sizeof(long))
            {
                Marshal.WriteInt64(variant, offset, 0);
            }

            Marshal.WriteInt16(variant, 0, VideoNativeMethods.VariantTypeInt64);
            Marshal.WriteInt64(variant, VideoNativeMethods.PropVariantValueOffset, Math.Max(0, position.Ticks));

            // Prazan GUID je vreme u jedinicama od 100 ns.
            _reader.SetCurrentPosition(Guid.Empty, variant);
        }
        finally
        {
            Marshal.FreeHGlobal(variant);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Marshal.ReleaseComObject(_reader);
        _device?.Dispose();
    }

    private static MediaFoundationVideoSource? Open(string path, D3D11VideoDevice? device)
    {
        IMFSourceReader? reader = null;
        try
        {
            var attributes = MediaFoundationApi.CreateAttributes(4);
            try
            {
                if (device is not null)
                {
                    attributes.SetUnknown(MediaFoundationVideoGuids.SourceReaderD3DManager, device.Manager);
                    attributes.SetUINT32(MediaFoundationVideoGuids.SourceReaderEnableAdvancedVideoProcessing, 1);
                    attributes.SetUINT32(MediaFoundationVideoGuids.ReadWriteEnableHardwareTransforms, 1);
                }
                else
                {
                    attributes.SetUINT32(MediaFoundationVideoGuids.SourceReaderEnableVideoProcessing, 1);
                    attributes.SetUINT32(MediaFoundationVideoGuids.SourceReaderDisableDxva, 1);
                }

                MediaFoundationInterop.MFCreateSourceReaderFromURL(path, attributes, out reader);
            }
            finally
            {
                Marshal.ReleaseComObject(attributes);
            }

            reader.SetStreamSelection(AllStreams, false);

            IMFMediaType native;
            try
            {
                reader.GetNativeMediaType(FirstVideoStream, 0, out native);
            }
            catch (COMException exception) when (exception.HResult == MfInvalidStreamNumber)
            {
                // Fajl nema sliku (samo zvuk).
                Marshal.ReleaseComObject(reader);
                device?.Dispose();
                return null;
            }

            Guid subtype;
            try
            {
                native.GetGUID(MediaFoundationVideoGuids.Subtype, out subtype);
            }
            finally
            {
                Marshal.ReleaseComObject(native);
            }

            reader.SetStreamSelection(FirstVideoStream, true);

            var output = MediaFoundationApi.CreateMediaType();
            try
            {
                output.SetGUID(MediaFoundationVideoGuids.MajorType, MediaFoundationVideoGuids.MediaTypeVideo);
                output.SetGUID(MediaFoundationVideoGuids.Subtype, MediaFoundationVideoGuids.VideoFormatRgb32);
                reader.SetCurrentMediaType(FirstVideoStream, IntPtr.Zero, output);
            }
            finally
            {
                Marshal.ReleaseComObject(output);
            }

            return new MediaFoundationVideoSource(reader, device, subtype);
        }
        catch (COMException exception)
        {
            if (reader is not null)
            {
                Marshal.ReleaseComObject(reader);
            }

            device?.Dispose();
            throw new VideoOpenException(path, Classify(exception.HResult), exception);
        }
        catch (InvalidDataException exception)
        {
            if (reader is not null)
            {
                Marshal.ReleaseComObject(reader);
            }

            device?.Dispose();
            throw new VideoOpenException(path, MediaOpenError.UnsupportedFormat, exception);
        }
    }

    private static MediaOpenError Classify(int hresult) => hresult switch
    {
        ErrorFileNotFound or ErrorPathNotFound => MediaOpenError.NotFound,
        MfUnsupportedByteStreamType
            or MfInvalidMediaType
            or MfInvalidStreamNumber
            or MfTopologyCodecNotFound
            or MfNoMoreTypes => MediaOpenError.UnsupportedFormat,
        _ => MediaOpenError.Unreadable,
    };

    // Svaki red se kopira posebno: korak reda (pitch) može biti veći od širine, a kod slike odozdo i negativan.
    private static void CopyRows(nint scanline0, int pitch, byte[] destination, int rowBytes, int height)
    {
        for (var row = 0; row < height; row++)
        {
            Marshal.Copy(scanline0 + ((nint)row * pitch), destination, row * rowBytes, rowBytes);
        }
    }

    private static void LogHardwareFailureOnce(ILogger logger, string path, Exception? failure)
    {
        if (Interlocked.Exchange(ref _isHardwareFailureLogged, 1) == 0)
        {
            LogHardwareUnavailable(logger, path, failure);
        }
    }

    private VideoFrame CopyFrame(IMFSample sample, TimeSpan start, TimeSpan duration, VideoFramePool pool)
    {
        var rowBytes = _width * BytesPerPixel;
        var pixels = pool.Rent(rowBytes * _height);

        sample.ConvertToContiguousBuffer(out var buffer);
        try
        {
            if (buffer is IMF2DBuffer buffer2D)
            {
                buffer2D.Lock2D(out var scanline0, out var pitch);
                try
                {
                    CopyRows(scanline0, pitch, pixels, rowBytes, _height);
                }
                finally
                {
                    buffer2D.Unlock2D();
                }
            }
            else
            {
                buffer.Lock(out var data, out _, out _);
                try
                {
                    // Negativan korak znači sliku odozdo: gornji red je poslednji u memoriji.
                    var pitch = _defaultStride;
                    var scanline0 = pitch >= 0 ? data : data + ((nint)(-pitch) * (_height - 1));
                    CopyRows(scanline0, pitch, pixels, rowBytes, _height);
                }
                finally
                {
                    buffer.Unlock();
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(buffer);
        }

        return new VideoFrame(pixels, _width, _height, start, duration);
    }

    private TimeSpan GetDuration(IMFSample sample)
    {
        try
        {
            sample.GetSampleDuration(out var ticks);
            if (ticks > 0)
            {
                return TimeSpan.FromTicks(ticks);
            }
        }
        catch (COMException)
        {
            // Uzorak bez trajanja: po broju slika u sekundi.
        }

        return _frameRate > 0 ? TimeSpan.FromSeconds(1 / _frameRate) : FallbackFrameDuration;
    }

    private void ReadCurrentType()
    {
        _reader.GetCurrentMediaType(FirstVideoStream, out var type);
        try
        {
            type.GetUINT64(MediaFoundationVideoGuids.FrameSize, out var size);
            _width = (int)(size >> HighWordShift);
            _height = (int)(size & LowWordMask);
            if (_width <= 0 || _height <= 0)
            {
                throw new InvalidDataException("Veličina slike nije poznata.");
            }

            _defaultStride = TryGetUInt32(type, MediaFoundationVideoGuids.DefaultStride) ?? (_width * BytesPerPixel);
            _frameRate = TryGetRatio(type, MediaFoundationVideoGuids.FrameRate) ?? 0;
            _pixelAspectRatio = TryGetRatio(type, MediaFoundationVideoGuids.PixelAspectRatio) ?? 1;
        }
        finally
        {
            Marshal.ReleaseComObject(type);
        }
    }

    private TimeSpan ReadDuration()
    {
        var variant = Marshal.AllocHGlobal(VideoNativeMethods.PropVariantSize);
        try
        {
            for (var offset = 0; offset < VideoNativeMethods.PropVariantSize; offset += sizeof(long))
            {
                Marshal.WriteInt64(variant, offset, 0);
            }

            _reader.GetPresentationAttribute(MediaSourceIndex, MediaFoundationVideoGuids.PresentationDuration, variant);
            var ticks = Marshal.ReadInt64(variant, VideoNativeMethods.PropVariantValueOffset);
            _ = VideoNativeMethods.PropVariantClear(variant);
            return ticks > 0 ? TimeSpan.FromTicks(ticks) : TimeSpan.Zero;
        }
        catch (COMException)
        {
            return TimeSpan.Zero;
        }
        finally
        {
            Marshal.FreeHGlobal(variant);
        }
    }

    private VideoStreamInfo CreateInfo() => new(
        _width,
        _height,
        _frameRate,
        _pixelAspectRatio,
        _duration,
        VideoCodecNames.FromSubtype(_subtype),
        IsHardwareAccelerated: _device is not null);

    private static int? TryGetUInt32(IMFMediaType type, Guid key)
    {
        try
        {
            type.GetUINT32(key, out var value);
            return value;
        }
        catch (COMException)
        {
            return null;
        }
    }

    // Razlomak u jednom 64-bitnom broju: brojilac u gornjih 32 bita, imenilac u donjih.
    private static double? TryGetRatio(IMFMediaType type, Guid key)
    {
        try
        {
            type.GetUINT64(key, out var packed);
            var numerator = (uint)(packed >> HighWordShift);
            var denominator = (uint)(packed & LowWordMask);
            return numerator > 0 && denominator > 0 ? (double)numerator / denominator : null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hardversko dekodovanje slike nije dostupno ({Path}); slika se dekoduje procesorom.")]
    private static partial void LogHardwareUnavailable(ILogger logger, string path, Exception? exception);
}
