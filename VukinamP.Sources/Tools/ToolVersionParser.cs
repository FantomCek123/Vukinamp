using System.Globalization;
using System.Text.RegularExpressions;

namespace VukinamP.Sources.Tools;

/// <summary>
/// Čita verziju iz izlaza <c>--version</c>: prvi broj oblika <c>a.b</c> do <c>a.b.c.d</c>. Pokriva yt-dlp
/// (<c>2025.11.12</c>, nightly <c>2025.11.12.234512</c>) i Deno (<c>deno 2.5.6 (stable, ...)</c>).
/// </summary>
public static partial class ToolVersionParser
{
    public static Version? Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var match = VersionPattern().Match(output);
        if (!match.Success)
        {
            return null;
        }

        var parts = match.Value.Split('.');
        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return null;
            }
        }

        return numbers.Length switch
        {
            2 => new Version(numbers[0], numbers[1]),
            3 => new Version(numbers[0], numbers[1], numbers[2]),
            _ => new Version(numbers[0], numbers[1], numbers[2], numbers[3]),
        };
    }

    [GeneratedRegex(@"(?<![\d.])\d{1,9}(\.\d{1,9}){1,3}(?![\d])", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
