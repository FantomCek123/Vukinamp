namespace VukinamP.VisHost;

/// <summary>Kratak dnevnik pomoćnog programa (vishost.log u folderu podešavanja), za dijagnozu dodataka koji ne rade.</summary>
internal static class HostLog
{
    private const string FileName = "vishost.log";
    private const long MaxBytes = 256 * 1024;

    private static readonly Lock Gate = new();
    private static string? _path;

    public static void Start(string directory)
    {
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, FileName);
        if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
        {
            File.Delete(_path);
        }

        Write("---- start " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
    }

    public static void Write(string line)
    {
        if (_path is null)
        {
            return;
        }

        lock (Gate)
        {
            try
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
            catch (IOException)
            {
                // Dnevnik nije bitan za rad dodatka.
            }
        }
    }
}
