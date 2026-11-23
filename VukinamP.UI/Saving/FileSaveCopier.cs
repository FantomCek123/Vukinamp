using VukinamP.UI.VideoWindow;

namespace VukinamP.UI.Saving;

/// <summary>
/// Kopiranje fajla za Ctrl+S. Kopija se piše u privremeni fajl pored cilja i tek na kraju dobija pravo ime, pa
/// prekinuto kopiranje (pun disk, izvađen USB) ne ostavlja pola fajla pod pravim imenom. Izvorni fajl se nikad ne menja.
/// </summary>
public static class FileSaveCopier
{
    private const string PartialSuffix = ".partial";

    /// <summary>
    /// Kopira u folder (pravi ga ako ne postoji) pod imenom <paramref name="fileName"/>. Ako je isti fajl već tamo
    /// (ista veličina), ne kopira ponovo; drugi fajl istog imena ostaje, a kopija dobija broj ("ime (2)").
    /// </summary>
    public static SaveFileResult CopyToFolder(string sourcePath, string fileName, string folder)
    {
        ArgumentNullException.ThrowIfNull(sourcePath);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(folder);

        var target = Path.Combine(folder, fileName);
        try
        {
            if (IsSameFile(sourcePath, target))
            {
                return new SaveFileResult(target, SaveFileOutcome.AlreadyThere);
            }

            Directory.CreateDirectory(folder);
            if (File.Exists(target))
            {
                if (new FileInfo(target).Length == new FileInfo(sourcePath).Length)
                {
                    return new SaveFileResult(target, SaveFileOutcome.AlreadyThere);
                }

                target = SnapshotFileName.GetFreePath(folder, fileName, File.Exists);
            }

            Copy(sourcePath, target);
            return new SaveFileResult(target, SaveFileOutcome.Copied);
        }
        catch (Exception exception) when (IsCopyError(exception))
        {
            return new SaveFileResult(target, SaveFileOutcome.Failed, exception);
        }
    }

    /// <summary>Kopira tačno na <paramref name="targetPath"/> (izbor iz dijaloga, koji je već pitao za zamenu postojećeg).</summary>
    public static SaveFileResult CopyTo(string sourcePath, string targetPath)
    {
        ArgumentNullException.ThrowIfNull(sourcePath);
        ArgumentNullException.ThrowIfNull(targetPath);

        try
        {
            if (IsSameFile(sourcePath, targetPath))
            {
                return new SaveFileResult(targetPath, SaveFileOutcome.AlreadyThere);
            }

            if (Path.GetDirectoryName(targetPath) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            Copy(sourcePath, targetPath);
            return new SaveFileResult(targetPath, SaveFileOutcome.Copied);
        }
        catch (Exception exception) when (IsCopyError(exception))
        {
            return new SaveFileResult(targetPath, SaveFileOutcome.Failed, exception);
        }
    }

    private static void Copy(string sourcePath, string targetPath)
    {
        var partial = targetPath + PartialSuffix;
        try
        {
            File.Copy(sourcePath, partial, overwrite: true);
            File.Move(partial, targetPath, overwrite: true);
        }
        catch (Exception exception) when (IsCopyError(exception))
        {
            TryDelete(partial);
            throw;
        }
    }

    private static bool IsCopyError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    private static bool IsSameFile(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ostaje samo privremeni fajl; pravo ime nije dirano.
        }
    }
}
