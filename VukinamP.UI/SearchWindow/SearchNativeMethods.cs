using System.Runtime.InteropServices;

namespace VukinamP.UI.SearchWindow;

/// <summary>Ikone tipova fajlova iz Windowsa, izgled liste kao u Exploreru, strelica redosleda u zaglavlju i izbor svega.</summary>
internal static class SearchNativeMethods
{
    public const uint FileAttributeDirectory = 0x10;
    public const uint FileAttributeNormal = 0x80;

    public const uint ShgfiIcon = 0x100;
    public const uint ShgfiSmallIcon = 0x1;
    public const uint ShgfiUseFileAttributes = 0x10;

    public const uint LvmFirst = 0x1000;
    public const uint LvmGetHeader = LvmFirst + 31;
    public const uint LvmSetItemState = LvmFirst + 43;
    public const uint LvmGetItemState = LvmFirst + 44;
    public const uint LvmSubItemHitTest = LvmFirst + 57;
    public const uint LvmSetSelectionMark = LvmFirst + 67;
    public const uint LvisFocused = 0x1;
    public const uint LvisSelected = 0x2;

    public const uint HdmFirst = 0x1200;
    public const uint HdmGetItemW = HdmFirst + 11;
    public const uint HdmSetItemW = HdmFirst + 12;
    public const uint HdiFormat = 0x4;
    public const int HdfSortDown = 0x200;
    public const int HdfSortUp = 0x400;

    private const int MaxPath = 260;
    private const int TypeNameLength = 80;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ShellFileInfo
    {
        public nint Icon;
        public int IconIndex;
        public uint Attributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxPath)]
        public string DisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = TypeNameLength)]
        public string TypeName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HeaderItem
    {
        public uint Mask;
        public int Width;
        public nint Text;
        public nint Bitmap;
        public int TextMax;
        public int Format;
        public nint Parameter;
        public int Image;
        public int Order;
        public uint Type;
        public nint Filter;
        public uint State;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ListItem
    {
        public uint Mask;
        public int Item;
        public int SubItem;
        public uint State;
        public uint StateMask;
        public nint Text;
        public int TextMax;
        public int Image;
        public nint Parameter;
        public int Indent;
        public int GroupId;
        public uint Columns;
        public nint ColumnList;
        public nint ColumnFormats;
        public int Group;
    }

    /// <summary>LVHITTESTINFO: red i kolona pod tačkom (LVM_SUBITEMHITTEST).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HitTestInfo
    {
        public int X;
        public int Y;
        public uint Flags;
        public int Item;
        public int SubItem;
        public int Group;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(nint window, out WindowRect rect);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern nint SHGetFileInfoW(string path, uint attributes, ref ShellFileInfo info, uint size, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(nint icon);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int SetWindowTheme(nint window, string? subAppName, string? subIdList);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern nint SendMessageW(nint window, uint message, nint wParam, ref HeaderItem lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern nint SendMessageW(nint window, uint message, nint wParam, ref ListItem lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern nint SendMessageW(nint window, uint message, nint wParam, ref HitTestInfo lParam);
}
