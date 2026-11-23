using System.IO.Enumeration;
using System.Security;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Čita diskove u indeks običnim nabrajanjem foldera, bez administratorskih prava (Everything čita MFT preko svog
/// servisa; to plejer ne može bez instalacije). Ceo C: sa oko 570.000 stavki traje 3–15 s. Skriveni i sistemski
/// fajlovi se čitaju (kao u Everything-u); folderi bez prava pristupa ostaju prazni, a spojevi i simboličke veze se
/// ne prate (inače bi se isti fajlovi pojavili dvaput ili u krug).
/// </summary>
public static class FileIndexScanner
{
    /// <summary>Na koliko dodatih stavki se javlja napredak.</summary>
    public const int ProgressInterval = 4096;

    private static readonly EnumerationOptions DirectoryOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    /// <summary>Diskovi koji se indeksiraju: lokalni i prenosivi (USB), spremni; mrežni i optički ne.</summary>
    public static IReadOnlyList<string> GetDefaultRoots()
    {
        var roots = new List<string>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady)
                {
                    roots.Add(drive.RootDirectory.FullName);
                }
            }
            catch (IOException)
            {
                // Disk je nestao dok se proverava.
            }
            catch (UnauthorizedAccessException)
            {
                // Disk bez prava pristupa se preskače.
            }
        }

        return roots;
    }

    /// <summary>Čita sve korene u <paramref name="builder"/>; <paramref name="onProgress"/> se zove na svakih <see cref="ProgressInterval"/> stavki.</summary>
    /// <exception cref="OperationCanceledException">Čitanje je prekinuto.</exception>
    public static void Scan(IReadOnlyList<string> roots, FileIndexBuilder builder, Action? onProgress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(builder);

        var pending = new Stack<(string Path, int Id)>();
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            var id = builder.AddRoot(root);
            pending.Push((WithTrailingSeparator(root), id));
        }

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (path, id) = pending.Pop();
            try
            {
                using var walker = new DirectoryWalker(path, id, builder, pending, onProgress);
                while (walker.MoveNext())
                {
                }
            }
            catch (IOException)
            {
                // Folder je nestao ili disk nije spreman; ostaje prazan.
            }
            catch (UnauthorizedAccessException)
            {
                // Bez prava pristupa; ostaje prazan.
            }
            catch (SecurityException)
            {
                // Isto.
            }
        }
    }

    // "C:" bez kose crte je trenutni folder na disku C, ne koren.
    private static string WithTrailingSeparator(string path) =>
        path.EndsWith(FileIndexLayout.PathSeparator) ? path : path + FileIndexLayout.PathSeparator;

    private sealed class DirectoryWalker(
        string directory,
        int parentId,
        FileIndexBuilder builder,
        Stack<(string Path, int Id)> pending,
        Action? onProgress) : FileSystemEnumerator<bool>(directory, DirectoryOptions)
    {
        protected override bool ShouldIncludeEntry(ref FileSystemEntry entry)
        {
            var isFolder = entry.IsDirectory;
            var id = builder.Add(parentId, entry.FileName, isFolder, isFolder ? -1 : entry.Length, entry.LastWriteTimeUtc);
            if (id < 0)
            {
                return false;
            }

            if (isFolder && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                pending.Push((entry.ToFullPath(), id));
            }

            if (id % ProgressInterval == 0)
            {
                onProgress?.Invoke();
            }

            return false;
        }

        protected override bool TransformEntry(ref FileSystemEntry entry) => false;

        protected override bool ContinueOnError(int error) => true;
    }
}
