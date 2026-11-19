using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace VuknamP.UI.Shell;

/// <summary>
/// Windows prečice preko Shell COM objekta <c>ShellLink</c> (<c>IShellLinkW</c> i <c>IPersistFile</c>), bez
/// WScript-a. Prečica pokazuje na program, radni folder je folder programa, a ikona je ikona programa.
/// </summary>
public sealed class ShellLinkStore : IShellLinkStore
{
    private const int MaxPath = 32767;
    private const int ReadMode = 0; // STGM_READ

    private static readonly Guid ShellLinkClassId = new("00021401-0000-0000-C000-000000000046");

    private ShellLinkStore()
    {
    }

    public static ShellLinkStore Instance { get; } = new();

    public string? ReadTarget(string linkPath)
    {
        ArgumentNullException.ThrowIfNull(linkPath);

        if (!File.Exists(linkPath))
        {
            return null;
        }

        var link = CreateLink();
        try
        {
            ((IPersistFile)link).Load(linkPath, ReadMode);
            var buffer = new StringBuilder(MaxPath);
            link.GetPath(buffer, buffer.Capacity, nint.Zero, 0);
            return buffer.Length == 0 ? null : buffer.ToString();
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    public void Write(string linkPath, string targetPath, string description)
    {
        ArgumentNullException.ThrowIfNull(linkPath);
        ArgumentNullException.ThrowIfNull(targetPath);
        ArgumentNullException.ThrowIfNull(description);

        if (Path.GetDirectoryName(linkPath) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        var link = CreateLink();
        try
        {
            link.SetPath(targetPath);
            link.SetWorkingDirectory(Path.GetDirectoryName(targetPath) ?? string.Empty);
            link.SetDescription(description);
            link.SetIconLocation(targetPath, 0);
            ((IPersistFile)link).Save(linkPath, fRemember: true);
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    public void Delete(string linkPath)
    {
        ArgumentNullException.ThrowIfNull(linkPath);
        File.Delete(linkPath);
    }

    private static IShellLinkW CreateLink()
    {
        var type = Type.GetTypeFromCLSID(ShellLinkClassId, throwOnError: true)!;
        return (IShellLinkW)Activator.CreateInstance(type)!;
    }

    // Redosled metoda mora da prati IShellLinkW iz ShObjIdl.h.
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, nint pfd, uint fFlags);

        void GetIDList(out nint ppidl);

        void SetIDList(nint pidl);

        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);

        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);

        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);

        void GetHotkey(out short pwHotkey);

        void SetHotkey(short wHotkey);

        void GetShowCmd(out int piShowCmd);

        void SetShowCmd(int iShowCmd);

        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);

        void Resolve(nint hwnd, uint fFlags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
