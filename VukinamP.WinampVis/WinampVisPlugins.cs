using Microsoft.Win32;

namespace VukinamP.WinampVis;

/// <summary>
/// Pronalazi instalirani Winamp i njegove vizualizacione dodatke (<c>Plugins\vis_*.dll</c>). Dodaci se ne isporučuju
/// uz VukinamP (Winamp licenca), nego se koriste oni sa računara.
/// </summary>
public static class WinampVisPlugins
{
    public const string PluginsFolder = "Plugins";

    public const string PluginPattern = "vis_*.dll";

    /// <summary>Podrazumevani dodatak (MilkDrop 2, glavna Winamp vizualizacija).</summary>
    public const string DefaultFileName = "vis_milk2.dll";

    private const string WinampExecutable = "winamp.exe";
    private const string WinampRegistryKey = @"Software\Winamp";
    private const string UninstallRegistryKey = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Winamp";

    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vis_milk2.dll"] = "MilkDrop 2",
        ["vis_milk.dll"] = "MilkDrop",
        ["vis_avs.dll"] = "Advanced Visualization Studio (AVS)",
        ["vis_g-force.dll"] = "G-Force",
        ["vis_nsfs.dll"] = "Nullsoft Tiny Fullscreen",
        ["vis_classic.dll"] = "Classic spectrum analyzer",
    };

    /// <summary>Folder instaliranog Winampa (registar, pa uobičajena mesta); null kad Winamp nije instaliran.</summary>
    public static string? FindWinampDirectory()
    {
        foreach (var candidate in Candidates())
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(Path.Combine(candidate, WinampExecutable)))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    /// <summary>Dodaci u folderu Winampa, po imenu; prazno kad folder ne postoji.</summary>
    public static IReadOnlyList<WinampVisPlugin> Find(string? winampDirectory)
    {
        if (string.IsNullOrWhiteSpace(winampDirectory))
        {
            return [];
        }

        var plugins = Path.Combine(winampDirectory, PluginsFolder);
        if (!Directory.Exists(plugins))
        {
            return [];
        }

        return [.. Directory.EnumerateFiles(plugins, PluginPattern)
            .Select(path => new WinampVisPlugin(Path.GetFileName(path), path, GetName(Path.GetFileName(path))))
            .OrderBy(plugin => plugin.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Ime za meni: poznato ime, ili ime fajla bez "vis_" i ".dll".</summary>
    public static string GetName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        if (KnownNames.TryGetValue(fileName, out var known))
        {
            return known;
        }

        var name = Path.GetFileNameWithoutExtension(fileName);
        return name.StartsWith("vis_", StringComparison.OrdinalIgnoreCase) && name.Length > 4 ? name[4..] : name;
    }

    private static IEnumerable<string?> Candidates()
    {
        yield return ReadRegistry(Registry.CurrentUser, WinampRegistryKey, valueName: string.Empty);
        yield return ReadRegistry(Registry.LocalMachine, UninstallRegistryKey, "InstallLocation");
        var uninstall = ReadRegistry(Registry.LocalMachine, UninstallRegistryKey, "UninstallString");
        yield return uninstall is null ? null : Path.GetDirectoryName(uninstall.Trim('"'));
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Winamp");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Winamp");
    }

    private static string? ReadRegistry(RegistryKey root, string keyPath, string valueName)
    {
        try
        {
            using var key = root.OpenSubKey(keyPath);
            return key?.GetValue(valueName) as string;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return null;
        }
    }
}
