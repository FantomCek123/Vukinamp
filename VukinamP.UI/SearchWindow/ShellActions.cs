using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using VukinamP.UI.Errors;

namespace VukinamP.UI.SearchWindow;

/// <summary>Radnje Windowsa nad pronađenim fajlom: otvaranje podrazumevanim programom, folder u Exploreru, kopiranje.</summary>
internal static class ShellActions
{
    private const string ExplorerProgram = "explorer.exe";
    private static readonly CompositeFormat SelectArgumentFormat = CompositeFormat.Parse("/select,\"{0}\"");
    private static readonly CompositeFormat OpenFailedFormat = CompositeFormat.Parse("\"{0}\" could not be opened: {1}");

    /// <summary>Otvara fajl ili folder kao dvoklik u Exploreru (program se pokreće, dokument otvara svojim programom).</summary>
    public static void Open(IWin32Window owner, string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Win32Exception exception)
        {
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, OpenFailedFormat, path, exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, OpenFailedFormat, path, exception.Message));
        }
    }

    /// <summary>Otvara folder u Exploreru sa izabranim fajlom (u Windows putanjama ne može da bude navodnik).</summary>
    public static void OpenPath(IWin32Window owner, string path)
    {
        try
        {
            var arguments = string.Format(CultureInfo.InvariantCulture, SelectArgumentFormat, path);
            using var process = Process.Start(new ProcessStartInfo(ExplorerProgram, arguments) { UseShellExecute = true });
        }
        catch (Win32Exception exception)
        {
            UserMessages.ShowError(owner, string.Format(CultureInfo.CurrentCulture, OpenFailedFormat, path, exception.Message));
        }
    }

    /// <summary>Pune putanje kao tekst, jedna u redu.</summary>
    public static void CopyPaths(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            Clipboard.SetText(string.Join(Environment.NewLine, paths));
        }
    }

    /// <summary>Fajlovi za "Paste" u Exploreru (i putanje kao tekst), kao Ctrl+C u Exploreru i Everything-u.</summary>
    public static void CopyFiles(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        var data = new DataObject();
        data.SetData(DataFormats.FileDrop, paths.ToArray());
        data.SetText(string.Join(Environment.NewLine, paths));
        Clipboard.SetDataObject(data, copy: true);
    }
}
