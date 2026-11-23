using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using VukinamP.Core.Media;

namespace VukinamP.UI.Shell;

/// <summary>
/// Drži povezivanje tipova fajlova u skladu sa podešavanjem <see cref="Settings.FileAssociationSetting"/>: uključeno
/// upisuje VukinamP u "Open with" (i ispravlja putanju kad je program premešten), isključeno ga briše.
/// </summary>
/// <remarks>
/// Pri pokretanju se samo upisuje (kad je uključeno): isključeno podešavanje ne briše ništa, jer bi druga kopija
/// programa (npr. prenosiva, sa svojim podešavanjima) inače obrisala povezivanje instalirane. Greška registra ide u log
/// i ne ruši plejer.
/// </remarks>
public sealed partial class FileAssociations
{
    private readonly FileAssociationRegistrar _registrar;
    private readonly Action _notifyShell;
    private readonly ILogger _logger;

    /// <param name="notifyShell">Javlja Exploreru da su se povezivanja promenila (ikone, "Open with").</param>
    public FileAssociations(FileAssociationRegistrar registrar, Action notifyShell, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(registrar);
        ArgumentNullException.ThrowIfNull(notifyShell);
        ArgumentNullException.ThrowIfNull(logger);

        _registrar = registrar;
        _notifyShell = notifyShell;
        _logger = logger;
    }

    /// <summary>Za program koji se izvršava, trenutnog korisnika i sve podržane audio formate.</summary>
    public static FileAssociations ForCurrentProcess(ILogger logger)
    {
        var executable = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, FileAssociationRegistrar.ApplicationName + ".exe");
        var registrar = new FileAssociationRegistrar(Registry.CurrentUser, "Software", executable, AudioFileTypes.Extensions);
        return new FileAssociations(registrar, NotifyShell, logger);
    }

    /// <summary>Pri pokretanju: uključeno podešavanje upisuje povezivanje ako nije tačno upisano.</summary>
    public void OnStartup(bool isEnabled)
    {
        if (isEnabled)
        {
            Apply(isEnabled: true);
        }
    }

    /// <summary>Upisuje ili briše povezivanje; ne radi ništa kad je već tako. Vraća da li je uspelo.</summary>
    public bool Apply(bool isEnabled)
    {
        try
        {
            if (isEnabled && !_registrar.IsRegistered())
            {
                _registrar.Register();
                LogRegistered(_logger);
                _notifyShell();
            }
            else if (!isEnabled && _registrar.HasAnyRegistration())
            {
                _registrar.Unregister();
                LogUnregistered(_logger);
                _notifyShell();
            }

            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException or IOException)
        {
            LogFailed(_logger, isEnabled, exception);
            return false;
        }
    }

    private static void NotifyShell() =>
        NativeMethods.SHChangeNotify(NativeMethods.ShcneAssocChanged, NativeMethods.ShcnfIdList, nint.Zero, nint.Zero);

    [LoggerMessage(Level = LogLevel.Information, Message = "VukinamP je upisan u \"Open with\" za audio fajlove.")]
    private static partial void LogRegistered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "VukinamP je uklonjen iz \"Open with\" za audio fajlove.")]
    private static partial void LogUnregistered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Povezivanje tipova fajlova nije uspelo (uključeno: {IsEnabled}).")]
    private static partial void LogFailed(ILogger logger, bool isEnabled, Exception exception);

    private static class NativeMethods
    {
        public const int ShcneAssocChanged = 0x08000000;
        public const uint ShcnfIdList = 0;

        [DllImport("shell32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
    }
}
