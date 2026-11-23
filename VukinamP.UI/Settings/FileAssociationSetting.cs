using System.Globalization;
using VukinamP.Core.Media;
using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Povezivanje tipova fajlova: VukinamP u "Open with" za podržane audio formate (vidi <see cref="Shell.FileAssociations"/>).
/// Podrazumevano isključeno: program ne dira povezivanja dok korisnik to ne zatraži.
/// </summary>
public sealed class FileAssociationSetting : BooleanSetting
{
    private const int DisplayOrder = 10;

    private FileAssociationSetting()
        : base(
            key: "windows.fileAssociation",
            group: SettingGroups.Windows,
            displayName: "Associate audio and video files",
            defaultValue: false,
            description: "Adds VukinamP to \"Open with\" for " + FormatExtensions() + " files. To open them with a "
                + "double-click, choose VukinamP when Windows asks how to open the file, or in Windows Settings > Apps > "
                + "Default apps. Turning this off removes VukinamP from \"Open with\".",
            order: DisplayOrder)
    {
    }

    public static FileAssociationSetting Instance { get; } = new();

    // "MP3, M4A, AAC, MP4, WAV and FLAC", iz spiska podržanih formata.
    private static string FormatExtensions()
    {
        var names = AudioFileTypes.Extensions.Select(extension => extension.TrimStart('.').ToUpper(CultureInfo.InvariantCulture)).ToList();
        return names.Count > 1 ? string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1] : string.Concat(names);
    }
}
