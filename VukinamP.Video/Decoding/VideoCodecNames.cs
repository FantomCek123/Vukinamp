using System.Buffers.Binary;

namespace VukinamP.Video.Decoding;

/// <summary>Čitljiv naziv kodeka iz Media Foundation podtipa (FourCC u prvom delu GUID-a) ili iz naziva FFmpeg-a.</summary>
public static class VideoCodecNames
{
    private const int FourCcLength = 4;

    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["H264"] = "H.264",
        ["AVC1"] = "H.264",
        ["HEVC"] = "HEVC",
        ["HVC1"] = "HEVC",
        ["MP4V"] = "MPEG-4",
        ["MP4S"] = "MPEG-4",
        ["M4S2"] = "MPEG-4",
        ["MPG1"] = "MPEG-1",
        ["MPG2"] = "MPEG-2",
        ["VP80"] = "VP8",
        ["VP90"] = "VP9",
        ["AV01"] = "AV1",
        ["WMV1"] = "WMV7",
        ["WMV2"] = "WMV8",
        ["WMV3"] = "WMV9",
        ["WVC1"] = "VC-1",
        ["MJPG"] = "MJPEG",
    };

    private static readonly Dictionary<string, string> FfmpegNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["h264"] = "H.264",
        ["hevc"] = "HEVC",
        ["vvc"] = "H.266",
        ["mpeg4"] = "MPEG-4",
        ["msmpeg4v1"] = "MPEG-4 (MS v1)",
        ["msmpeg4v2"] = "MPEG-4 (MS v2)",
        ["msmpeg4v3"] = "MPEG-4 (MS v3)",
        ["mpeg1video"] = "MPEG-1",
        ["mpeg2video"] = "MPEG-2",
        ["vp8"] = "VP8",
        ["vp9"] = "VP9",
        ["av1"] = "AV1",
        ["wmv1"] = "WMV7",
        ["wmv2"] = "WMV8",
        ["wmv3"] = "WMV9",
        ["vc1"] = "VC-1",
        ["mjpeg"] = "MJPEG",
        ["theora"] = "Theora",
        ["rv30"] = "RealVideo 3",
        ["rv40"] = "RealVideo 4",
        ["flv1"] = "Sorenson H.263",
        ["h263"] = "H.263",
        ["prores"] = "ProRes",
        ["dvvideo"] = "DV",
    };

    /// <summary>Naziv kodeka iz FFprobe-a (<c>hevc</c>, <c>vp9</c>): "HEVC", "VP9"…; nepoznat velikim slovima.</summary>
    public static string FromFfmpegName(string codecName)
    {
        ArgumentNullException.ThrowIfNull(codecName);

        if (string.IsNullOrWhiteSpace(codecName))
        {
            return "unknown";
        }

        return FfmpegNames.TryGetValue(codecName, out var name) ? name : codecName.ToUpperInvariant();
    }

    /// <summary>"H.264", "HEVC"…; nepoznat FourCC kakav jeste; podtip koji nije FourCC: "unknown".</summary>
    public static string FromSubtype(Guid subtype)
    {
        Span<byte> bytes = stackalloc byte[16];
        subtype.TryWriteBytes(bytes);
        var data1 = BinaryPrimitives.ReadUInt32LittleEndian(bytes);

        Span<char> fourCc = stackalloc char[FourCcLength];
        for (var index = 0; index < FourCcLength; index++)
        {
            var character = (char)((data1 >> (8 * index)) & 0xFF);
            if (character is < ' ' or > '~')
            {
                return "unknown";
            }

            fourCc[index] = character;
        }

        var text = new string(fourCc).Trim();
        return KnownNames.TryGetValue(text, out var name) ? name : text;
    }
}
