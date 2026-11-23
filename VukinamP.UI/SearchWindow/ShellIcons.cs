using System.Runtime.InteropServices;
using VukinamP.Sources.FileSearch;
using static VukinamP.UI.SearchWindow.SearchNativeMethods;

namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Male ikone za listu rezultata, iste kao u Exploreru: po ekstenziji (fajl se ne otvara, pa je brzo i za hiljade
/// redova), ikona foldera, a za disk prava ikona diska. Svaka ikona se traži od Windowsa samo jednom.
/// </summary>
internal sealed class ShellIcons : IDisposable
{
    private const string FolderKey = "|folder";
    private const string NoExtensionKey = "|file";
    private const string FolderSample = "folder";
    private const string FileSample = "file";
    private const int NoIcon = -1;

    private readonly Dictionary<string, int> _indexes = new(StringComparer.OrdinalIgnoreCase);

    public ShellIcons(Size size)
    {
        Images = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = size };

        // Ručka odmah: slike se tada kopiraju u Windows listu, pa privremena slika može da se zatvori.
        _ = Images.Handle;
    }

    public ImageList Images { get; }

    /// <summary>Broj ikone u <see cref="Images"/>; −1 kad Windows nema ikonu.</summary>
    public int GetIndex(FileSearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        string key;
        string sample;
        uint attributes;
        var useAttributes = true;
        if (item.IsDrive)
        {
            key = item.Name;
            sample = item.FullPath;
            attributes = 0;
            useAttributes = false;
        }
        else if (item.IsFolder)
        {
            key = FolderKey;
            sample = FolderSample;
            attributes = FileAttributeDirectory;
        }
        else
        {
            var extension = Path.GetExtension(item.Name);
            key = extension.Length == 0 ? NoExtensionKey : extension;
            sample = FileSample + extension;
            attributes = FileAttributeNormal;
        }

        if (!_indexes.TryGetValue(key, out var index))
        {
            index = Load(sample, attributes, useAttributes);
            _indexes[key] = index;
        }

        return index;
    }

    public void Dispose() => Images.Dispose();

    private int Load(string path, uint attributes, bool useAttributes)
    {
        var info = new ShellFileInfo();
        var flags = ShgfiIcon | ShgfiSmallIcon | (useAttributes ? ShgfiUseFileAttributes : 0);
        if (SHGetFileInfoW(path, attributes, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), flags) == 0 || info.Icon == 0)
        {
            return NoIcon;
        }

        try
        {
            using var icon = Icon.FromHandle(info.Icon);
            using var bitmap = icon.ToBitmap();
            Images.Images.Add(bitmap);
            return Images.Images.Count - 1;
        }
        finally
        {
            DestroyIcon(info.Icon);
        }
    }
}
