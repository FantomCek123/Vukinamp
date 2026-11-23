namespace VukinamP.UI.Shell;

/// <summary>
/// Dogovor sa instalerom (<c>installer\VukinamP.iss</c>, Inno Setup); iste vrednosti su upisane i tamo, pa se menjaju
/// zajedno.
/// </summary>
public static class InstallerIntegration
{
    /// <summary>
    /// Mutex koji drži pokrenut VukinamP (prva instanca, dok radi). Instaler (<c>AppMutex</c>) po njemu vidi da je
    /// program otvoren i traži da se zatvori pre nadogradnje ili deinstalacije.
    /// </summary>
    public const string RunningMutexName = "VukinamP.Running";

    /// <summary>
    /// Argument kojim deinstaler pokreće program: briše VukinamP iz "Open with" (ono što je upisalo podešavanje
    /// "Associate audio and video files") i izlazi, bez prozora.
    /// </summary>
    public const string UnregisterArgument = "--unregister";

    /// <summary>Da li je program pokrenut samo da obriše svoje upise (deinstalacija).</summary>
    public static bool IsUnregister(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Count == 1 && string.Equals(args[0], UnregisterArgument, StringComparison.OrdinalIgnoreCase);
    }
}
