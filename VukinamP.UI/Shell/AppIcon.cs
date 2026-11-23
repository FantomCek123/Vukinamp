namespace VukinamP.UI.Shell;

/// <summary>
/// Ikona programa (<c>VukinamP.ico</c>, ista kao ikona exe-a): za prozor, traku zadataka i tray. Fajl ima više veličina
/// (16–256), a Windows bira odgovarajuću za DPI.
/// </summary>
internal static class AppIcon
{
    private const string ResourceName = "VukinamP.ico";

    /// <summary>Nova ikona sa svim veličinama; pozivalac je zatvara.</summary>
    public static Icon Load() => Load(SystemInformation.IconSize);

    /// <summary>Nova ikona veličine najbliže <paramref name="size"/>; pozivalac je zatvara.</summary>
    public static Icon Load(Size size)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ikona '{ResourceName}' nije ugrađena u program.");
        return new Icon(stream, size);
    }
}
