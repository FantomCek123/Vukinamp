using System.Runtime.InteropServices;
using NAudio.MediaFoundation;

namespace VukinamP.Tests.Video;

/// <summary>
/// Pravi kratak MP4 (H.264) preko Media Foundation enkodera: svaka slika je jednobojna, a njen redni broj je
/// zapisan u svetlini (<see cref="GetLevel"/>), pa test posle dekodovanja zna koja je slika prikazana.
/// </summary>
internal static class SyntheticVideoWriter
{
    public const int Width = 160;
    public const int Height = 96;

    private const int BytesPerPixel = 4;
    private const int Bitrate = 2_000_000;
    private const int ProgressiveInterlaceMode = 2;
    private const int FirstLevel = 16;
    private const int LevelStep = 8;
    private const int HighWordShift = 32;

    private static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    private static readonly Guid PixelAspectRatio = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    private static readonly Guid InterlaceMode = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    private static readonly Guid AverageBitrate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    private static readonly Guid MediaTypeVideo = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid FormatRgb32 = new("00000016-0000-0010-8000-00aa00389b71");
    private static readonly Guid FormatH264 = new("34363248-0000-0010-8000-00aa00389b71");

    /// <summary>Najviše slika za koje svetlina još razlikuje redni broj.</summary>
    public const int MaxFrames = 29;

    /// <summary>Svetlina (0–255) slike sa rednim brojem <paramref name="index"/>.</summary>
    public static int GetLevel(int index) => FirstLevel + (index * LevelStep);

    /// <summary>Redni broj slike po prosečnoj svetlini (enkoder malo pomeri boje).</summary>
    public static int GetIndex(double level) => (int)Math.Round((level - FirstLevel) / LevelStep);

    /// <summary>Upisuje <paramref name="frameCount"/> slika, <paramref name="framesPerSecond"/> u sekundi.</summary>
    public static void Write(string path, int frameCount, int framesPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frameCount, MaxFrames);

        MediaFoundationApi.Startup();
        MediaFoundationInterop.MFCreateSinkWriterFromURL(path, null, null, out var writer);
        try
        {
            var output = CreateType(FormatH264, framesPerSecond);
            output.SetUINT32(AverageBitrate, Bitrate);
            writer.AddStream(output, out var stream);
            Marshal.ReleaseComObject(output);

            var input = CreateType(FormatRgb32, framesPerSecond);
            writer.SetInputMediaType(stream, input, null);
            Marshal.ReleaseComObject(input);

            writer.BeginWriting();
            var frameTicks = TimeSpan.TicksPerSecond / framesPerSecond;
            var length = Width * Height * BytesPerPixel;
            var pixels = new byte[length];
            for (var index = 0; index < frameCount; index++)
            {
                var level = (byte)GetLevel(index);
                for (var offset = 0; offset < length; offset += BytesPerPixel)
                {
                    pixels[offset] = level;
                    pixels[offset + 1] = level;
                    pixels[offset + 2] = level;
                    pixels[offset + 3] = 0;
                }

                var buffer = MediaFoundationApi.CreateMemoryBuffer(length);
                buffer.Lock(out var data, out _, out _);
                Marshal.Copy(pixels, 0, data, length);
                buffer.Unlock();
                buffer.SetCurrentLength(length);

                var sample = MediaFoundationApi.CreateSample();
                sample.AddBuffer(buffer);
                sample.SetSampleTime(index * frameTicks);
                sample.SetSampleDuration(frameTicks);
                writer.WriteSample(stream, sample);
                Marshal.ReleaseComObject(sample);
                Marshal.ReleaseComObject(buffer);
            }

            writer.DoFinalize();
        }
        finally
        {
            Marshal.ReleaseComObject(writer);
        }
    }

    /// <summary>Prosečna svetlina slike (zeleni kanal), iz srednjeg dela slike.</summary>
    public static double AverageLevel(VukinamP.Video.Frames.VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        long sum = 0;
        var count = 0;
        for (var row = frame.Height / 4; row < frame.Height * 3 / 4; row++)
        {
            for (var column = frame.Width / 4; column < frame.Width * 3 / 4; column++)
            {
                sum += frame.Pixels[(row * frame.Stride) + (column * BytesPerPixel) + 1];
                count++;
            }
        }

        return (double)sum / count;
    }

    private static IMFMediaType CreateType(Guid subtype, int framesPerSecond)
    {
        var type = MediaFoundationApi.CreateMediaType();
        type.SetGUID(MajorType, MediaTypeVideo);
        type.SetGUID(Subtype, subtype);
        type.SetUINT32(InterlaceMode, ProgressiveInterlaceMode);
        type.SetUINT64(FrameSize, ((long)Width << HighWordShift) | Height);
        type.SetUINT64(FrameRate, ((long)framesPerSecond << HighWordShift) | 1);
        type.SetUINT64(PixelAspectRatio, (1L << HighWordShift) | 1);
        return type;
    }
}
