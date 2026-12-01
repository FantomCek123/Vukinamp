using System.Globalization;
using System.Text;

namespace VukinamP.UI;

/// <summary>Natpisi u glavnom prozoru dok se spoljni alat preuzima (FFmpeg, yt-dlp, Deno).</summary>
public static class ToolNoticeText
{
    private static readonly CompositeFormat DownloadingFormat = CompositeFormat.Parse("Downloading {0} (first time only)…");
    private static readonly CompositeFormat FailedFormat = CompositeFormat.Parse("Could not download {0}");

    public static string FormatDownloading(string toolName) => Format(DownloadingFormat, toolName);

    public static string FormatFailed(string toolName) => Format(FailedFormat, toolName);

    private static string Format(CompositeFormat format, string toolName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);
        return string.Format(CultureInfo.InvariantCulture, format, toolName);
    }
}
