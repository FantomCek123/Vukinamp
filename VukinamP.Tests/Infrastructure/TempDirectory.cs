namespace VukinamP.Tests.Infrastructure;

/// <summary>Privremeni folder za testove sa pravim fajlovima; briše se na kraju testa.</summary>
internal sealed class TempDirectory : IDisposable
{
    private const string RootFolderName = "VukinamP.Tests";

    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), RootFolderName, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Zaključan fajl ne sme da obori test; Temp se ionako čisti.
        }
    }
}
