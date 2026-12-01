using System.Globalization;
using System.Text.Json;

namespace VukinamP.Ffmpeg.Probing;

/// <summary>
/// Čita izlaz <c>ffprobe -print_format json -show_format -show_streams</c>. Tolerantno: polje koje nedostaje ili ima
/// neočekivan oblik je nula (brojeve FFprobe piše čas kao broj, čas kao tekst), a zapis bez indeksa se preskače.
/// </summary>
public static class FfprobeJsonParser
{
    private const char RatioSeparator = '/';
    private const char AspectSeparator = ':';

    /// <exception cref="FormatException">Izlaz nije JSON objekat.</exception>
    public static MediaProbe Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
        }
        catch (JsonException exception)
        {
            throw new FormatException("Izlaz FFprobe-a nije ispravan JSON.", exception);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("Izlaz FFprobe-a nije JSON objekat.");
            }

            var streams = new List<ProbedTrack>();
            var streamDuration = 0.0;
            if (root.TryGetProperty("streams", out var streamArray) && streamArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in streamArray.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.Object && TryReadStream(element, out var stream))
                    {
                        streams.Add(stream);
                        streamDuration = Math.Max(streamDuration, ReadDouble(element, "duration"));
                    }
                }
            }

            var duration = root.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Object
                ? ReadDouble(format, "duration")
                : 0;
            if (duration <= 0)
            {
                duration = streamDuration;
            }

            return new MediaProbe(ToTime(duration), streams);
        }
    }

    /// <summary>Razlomak FFprobe-a (<c>24000/1001</c>) ili broj; nula kad nije ispravan ili je imenilac nula.</summary>
    public static double ParseRatio(string? text, char separator = RatioSeparator)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var parts = text.Split(separator);
        if (parts.Length == 1)
        {
            return TryParse(parts[0], out var value) ? value : 0;
        }

        if (parts.Length != 2
            || !TryParse(parts[0], out var numerator)
            || !TryParse(parts[1], out var denominator)
            || denominator == 0)
        {
            return 0;
        }

        var ratio = numerator / denominator;
        return double.IsFinite(ratio) && ratio > 0 ? ratio : 0;
    }

    private static bool TryReadStream(JsonElement element, out ProbedTrack stream)
    {
        stream = null!;
        if (!element.TryGetProperty("index", out var indexElement) || !indexElement.TryGetInt32(out var index) || index < 0)
        {
            return false;
        }

        var kind = ReadString(element, "codec_type") switch
        {
            "audio" => ProbedTrackKind.Audio,
            "video" => ProbedTrackKind.Video,
            "subtitle" => ProbedTrackKind.Subtitle,
            _ => ProbedTrackKind.Other,
        };

        var frameRate = ParseRatio(ReadString(element, "avg_frame_rate"));
        if (frameRate <= 0)
        {
            frameRate = ParseRatio(ReadString(element, "r_frame_rate"));
        }

        var aspect = ParseRatio(ReadString(element, "sample_aspect_ratio"), AspectSeparator);
        var disposition = element.TryGetProperty("disposition", out var dispositionElement) && dispositionElement.ValueKind == JsonValueKind.Object
            ? dispositionElement
            : default;
        var language = element.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Object
            ? ReadString(tags, "language")
            : null;

        stream = new ProbedTrack
        {
            Index = index,
            Kind = kind,
            CodecName = ReadString(element, "codec_name") ?? string.Empty,
            SampleRate = (int)ReadDouble(element, "sample_rate"),
            Channels = (int)ReadDouble(element, "channels"),
            Width = (int)ReadDouble(element, "width"),
            Height = (int)ReadDouble(element, "height"),
            FrameRate = frameRate,
            SampleAspectRatio = aspect > 0 ? aspect : 1,
            IsDefault = disposition.ValueKind == JsonValueKind.Object && ReadDouble(disposition, "default") > 0,
            IsAttachedPicture = disposition.ValueKind == JsonValueKind.Object && ReadDouble(disposition, "attached_pic") > 0,
            Language = string.IsNullOrWhiteSpace(language) ? null : language,
        };
        return true;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double ReadDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return 0;
        }

        var number = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when TryParse(value.GetString(), out var parsed) => parsed,
            _ => 0,
        };
        return double.IsFinite(number) && number > 0 ? number : 0;
    }

    private static bool TryParse(string? text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static TimeSpan ToTime(double seconds) =>
        seconds > 0 && seconds < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
}
