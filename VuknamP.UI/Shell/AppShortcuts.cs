using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace VuknamP.UI.Shell;

/// <summary>
/// Prečice "VuknamP" u Start meniju (Windows pretraga ga tada nađe kad se ukuca "vuknamp") i na desktopu, po
/// podešavanjima <see cref="Settings.StartMenuShortcutSetting"/> i <see cref="Settings.DesktopShortcutSetting"/>.
/// Program se ne instalira: folder se samo prekopira, a prečice pokazuju na program koji je pokrenut, pa se posle
/// premeštanja foldera same isprave pri sledećem pokretanju.
/// </summary>
/// <remarks>
/// Pri pokretanju se prečice samo prave ili ispravljaju (kad je uključeno): isključeno podešavanje ne briše ništa,
/// jer bi druga kopija programa (npr. prenosiva, sa svojim podešavanjima) inače obrisala prečice ove. Isključivanje u
/// Preferences briše prečicu, ali samo ako pokazuje na VuknamP. Greška ide u log i ne ruši plejer.
/// </remarks>
public sealed partial class AppShortcuts
{
    public const string LinkFileName = "VuknamP.lnk";
    public const string Description = "VuknamP music player";

    private readonly IShellLinkStore _store;
    private readonly string _executablePath;
    private readonly string _startMenuLink;
    private readonly string _desktopLink;
    private readonly ILogger _logger;

    /// <param name="executablePath">Puna putanja programa na koji prečice pokazuju.</param>
    /// <param name="startMenuFolder">Folder programa u Start meniju (<c>…\Start Menu\Programs</c>, za trenutnog korisnika).</param>
    /// <param name="desktopFolder">Desktop trenutnog korisnika.</param>
    public AppShortcuts(IShellLinkStore store, string executablePath, string startMenuFolder, string desktopFolder, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(startMenuFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopFolder);
        ArgumentNullException.ThrowIfNull(logger);

        _store = store;
        _executablePath = executablePath;
        _startMenuLink = Path.Combine(startMenuFolder, LinkFileName);
        _desktopLink = Path.Combine(desktopFolder, LinkFileName);
        _logger = logger;
    }

    public string StartMenuLink => _startMenuLink;

    public string DesktopLink => _desktopLink;

    /// <summary>Za program koji se izvršava i trenutnog korisnika.</summary>
    public static AppShortcuts ForCurrentProcess(ILogger logger) =>
        new(
            ShellLinkStore.Instance,
            Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "VuknamP.exe"),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            logger);

    /// <summary>Pri pokretanju: uključene prečice se prave ili ispravljaju (program je premešten); isključene se ne diraju.</summary>
    public void OnStartup(bool startMenu, bool desktop)
    {
        if (startMenu)
        {
            ApplyStartMenu(isEnabled: true);
        }

        if (desktop)
        {
            ApplyDesktop(isEnabled: true);
        }
    }

    /// <summary>Pravi ili briše prečicu u Start meniju; vraća da li je uspelo.</summary>
    public bool ApplyStartMenu(bool isEnabled) => Apply(_startMenuLink, isEnabled);

    /// <summary>Pravi ili briše prečicu na desktopu; vraća da li je uspelo.</summary>
    public bool ApplyDesktop(bool isEnabled) => Apply(_desktopLink, isEnabled);

    private bool Apply(string linkPath, bool isEnabled)
    {
        try
        {
            var target = _store.ReadTarget(linkPath);
            if (isEnabled && !IsSamePath(target, _executablePath))
            {
                _store.Write(linkPath, _executablePath, Description);
                LogCreated(_logger, linkPath, _executablePath);
            }
            else if (!isEnabled && target is not null && IsVuknamP(target))
            {
                _store.Delete(linkPath);
                LogDeleted(_logger, linkPath);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException)
        {
            LogFailed(_logger, linkPath, isEnabled, exception);
            return false;
        }
    }

    // Prečica istog imena koja pokazuje na drugi program je korisnikova; ne briše se.
    private bool IsVuknamP(string target) =>
        IsSamePath(target, _executablePath)
        || string.Equals(Path.GetFileName(target), Path.GetFileName(_executablePath), StringComparison.OrdinalIgnoreCase);

    private static bool IsSamePath(string? left, string right) =>
        left is not null && string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    [LoggerMessage(Level = LogLevel.Information, Message = "Prečica {Link} pokazuje na {Target}.")]
    private static partial void LogCreated(ILogger logger, string link, string target);

    [LoggerMessage(Level = LogLevel.Information, Message = "Prečica {Link} je obrisana.")]
    private static partial void LogDeleted(ILogger logger, string link);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Prečica {Link} nije sređena (uključeno: {IsEnabled}).")]
    private static partial void LogFailed(ILogger logger, string link, bool isEnabled, Exception exception);
}
