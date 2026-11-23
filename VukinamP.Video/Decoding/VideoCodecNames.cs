using System.Buffers.Binary;

namespace VukinamP.Video.Decoding;

/// <summary>Čitljiv naziv kodeka iz Media Foundation podtipa (FourCC u prvom delu GUID-a).</summary>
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
