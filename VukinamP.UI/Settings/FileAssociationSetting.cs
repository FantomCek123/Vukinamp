using System.Globalization;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Povezivanje tipova fajlova: VukinamP u "Open with" za sve podržane audio i video formate (vidi <see cref="Shell.FileAssociations"/>).
/// Podrazumevano isključeno: program ne dira povezivanja dok korisnik to ne zatraži.
/// </summary>
public sealed class FileAssociationSetting : BooleanSetting
{
    private const int DisplayOrder = 10;

    // Pre Instance: statička polja se prave redom kojim su napisana, a konstruktor ih koristi.
    private static readonly string[] Examples = [".mp3", ".m4a", ".flac", ".wav", ".wma", ".ogg", ".opus", ".mp4", ".mkv", ".avi", ".webm"];

    private FileAssociationSetting()
        : base(
            key: "windows.fileAssociation",
            group: SettingGroups.Windows,
            displayName: "Associate audio and video files",
            defaultValue: false,
            description: "Adds VukinamP to \"Open with\" for " + FormatExtensions() + ". To open them with a "
                + "double-click, choose VukinamP when Windows asks how to open the file, or in Windows Settings > Apps > "
                + "Default apps. Turning this off removes VukinamP from \"Open with\".",
            order: DisplayOrder)
    {
    }

    public static FileAssociationSetting Instance { get; } = new();

    /// <summary>Najpoznatiji formati koji se navode u opisu (ostali se samo broje).</summary>
    public static IReadOnlyList<string> ExampleExtensions => Examples;

    // "all 73 supported audio and video formats (MP3, M4A, ..., WEBM and more)": spisak svih bi bio predugačak za prozor podešavanja.
    private static string FormatExtensions()
    {
        var examples = Examples
            .Where(AudioFileTypes.Extensions.Contains)
            .Select(extension => extension.TrimStart('.').ToUpper(CultureInfo.InvariantCulture));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"all {AudioFileTypes.Extensions.Count} supported audio and video formats ({string.Join(", ", examples)} and more)");
    }
}
