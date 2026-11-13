using Microsoft.Win32;

namespace VuknamP.UI.Shell;

/// <summary>
/// Upis programa u "Open with" za podržane audio fajlove, samo za trenutnog korisnika (<c>HKCU\Software\Classes</c>,
/// bez administratorskih prava).
/// </summary>
/// <remarks>
/// <para>
/// Upisuje se: ProgID <see cref="ProgId"/> (komanda za otvaranje i ikona), <c>Applications\VuknamP.exe</c> (naziv u
/// spisku "Open with"), <c>OpenWithProgids</c> svake ekstenzije i Capabilities sa <c>RegisteredApplications</c>
/// (VuknamP se pojavljuje u Settings > Apps > Default apps).
/// </para>
/// <para>
/// Podrazumevani program se ne menja: od Windowsa 8 to bira samo korisnik (izbor je zaštićen), pa Windows sam ponudi
/// VuknamP sledeći put kad se otvori takav fajl, ili ga korisnik izabere u podešavanjima Windowsa. Brisanje uklanja
/// samo ono što je ovde upisano; tuđe vrednosti iste ekstenzije ostaju.
/// </para>
/// </remarks>
public sealed class FileAssociationRegistrar
{
    public const string ProgId = "VuknamP.AudioFile";
    public const string ApplicationName = "VuknamP";

    private const string ClassesPath = "Classes";
    private const string ApplicationsPath = @"Classes\Applications";
    private const string RegisteredApplicationsPath = "RegisteredApplications";
    private const string CapabilitiesPath = @"VuknamP\Capabilities";
    private const string ApplicationKeyPath = "VuknamP";
    private const string OpenWithProgIdsName = "OpenWithProgids";
    private const string SupportedTypesName = "SupportedTypes";
    private const string FileAssociationsName = "FileAssociations";
    private const string OpenCommandPath = @"shell\open\command";
    private const string OpenVerbPath = @"shell\open";
    private const string DefaultIconName = "DefaultIcon";
    private const string FriendlyAppNameValue = "FriendlyAppName";
    private const string MultiSelectModelValue = "MultiSelectModel";
    private const string ApplicationNameValue = "ApplicationName";
    private const string ApplicationDescriptionValue = "ApplicationDescription";

    // Explorer za više izabranih fajlova pokreće jedan proces sa svima, umesto po jedan za svaki.
    private const string MultiSelectPlayer = "Player";
    private const string TypeName = "VuknamP audio file";
    private const string ApplicationDescription = "Winamp-style music player.";

    private readonly RegistryKey _hive;
    private readonly string _softwarePath;
    private readonly string _executablePath;
    private readonly IReadOnlyList<string> _extensions;

    /// <param name="hive">Koren registra (<see cref="Registry.CurrentUser"/>; testovi daju isti, uz svoju putanju).</param>
    /// <param name="softwarePath">Putanja ključa <c>Software</c> u korenu (testovi: privremeni ključ).</param>
    /// <param name="executablePath">Puna putanja programa koji otvara fajlove.</param>
    /// <param name="extensions">Ekstenzije sa tačkom (<c>.mp3</c>).</param>
    public FileAssociationRegistrar(RegistryKey hive, string softwarePath, string executablePath, IReadOnlyList<string> extensions)
    {
        ArgumentNullException.ThrowIfNull(hive);
        ArgumentException.ThrowIfNullOrWhiteSpace(softwarePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(extensions);

        _hive = hive;
        _softwarePath = softwarePath;
        _executablePath = executablePath;
        _extensions = extensions;
    }

    /// <summary>Komanda kojom Windows otvara fajl (<c>"…\VuknamP.exe" "%1"</c>).</summary>
    public string OpenCommand => $"\"{_executablePath}\" \"%1\"";

    private string ExecutableFileName => Path.GetFileName(_executablePath);

    private string CapabilitiesRegistryPath => _softwarePath + @"\" + CapabilitiesPath;

    /// <summary>Da li je sve upisano i pokazuje na ovaj program (posle premeštanja programa nije).</summary>
    public bool IsRegistered()
    {
        using var software = _hive.OpenSubKey(_softwarePath);
        if (software is null)
        {
            return false;
        }

        using var command = software.OpenSubKey(Combine(ClassesPath, ProgId, OpenCommandPath));
        using var registered = software.OpenSubKey(RegisteredApplicationsPath);
        if (!string.Equals(command?.GetValue(name: null) as string, OpenCommand, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(registered?.GetValue(ApplicationName) as string, CapabilitiesRegistryPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var extension in _extensions)
        {
            using var openWith = software.OpenSubKey(Combine(ClassesPath, extension, OpenWithProgIdsName));
            if (openWith?.GetValue(ProgId) is null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Da li je išta od ovoga upisano (i za drugu putanju programa).</summary>
    public bool HasAnyRegistration()
    {
        using var software = _hive.OpenSubKey(_softwarePath);
        if (software is null)
        {
            return false;
        }

        using var progId = software.OpenSubKey(Combine(ClassesPath, ProgId));
        using var registered = software.OpenSubKey(RegisteredApplicationsPath);
        return progId is not null || registered?.GetValue(ApplicationName) is not null;
    }

    /// <summary>Upisuje (ili ispravlja) povezivanje za ovaj program.</summary>
    public void Register()
    {
        using var software = _hive.CreateSubKey(_softwarePath);
        var icon = $"\"{_executablePath}\",0";

        using (var progId = software.CreateSubKey(Combine(ClassesPath, ProgId)))
        {
            progId.SetValue(name: null, TypeName);
            WriteDefault(progId, DefaultIconName, icon);
            WriteOpenVerb(progId);
        }

        using (var application = software.CreateSubKey(Combine(ApplicationsPath, ExecutableFileName)))
        {
            application.SetValue(FriendlyAppNameValue, ApplicationName);
            WriteDefault(application, DefaultIconName, icon);
            WriteOpenVerb(application);
            using var supported = application.CreateSubKey(SupportedTypesName);
            foreach (var extension in _extensions)
            {
                supported.SetValue(extension, string.Empty);
            }
        }

        using (var capabilities = software.CreateSubKey(CapabilitiesPath))
        {
            capabilities.SetValue(ApplicationNameValue, ApplicationName);
            capabilities.SetValue(ApplicationDescriptionValue, ApplicationDescription);
            using var associations = capabilities.CreateSubKey(FileAssociationsName);
            foreach (var extension in _extensions)
            {
                associations.SetValue(extension, ProgId);
            }
        }

        foreach (var extension in _extensions)
        {
            using var openWith = software.CreateSubKey(Combine(ClassesPath, extension, OpenWithProgIdsName));
            openWith.SetValue(ProgId, string.Empty);
        }

        using var registered = software.CreateSubKey(RegisteredApplicationsPath);
        registered.SetValue(ApplicationName, CapabilitiesRegistryPath);
    }

    /// <summary>Briše sve što je <see cref="Register"/> upisao; tuđe vrednosti ostaju.</summary>
    public void Unregister()
    {
        using var software = _hive.OpenSubKey(_softwarePath, writable: true);
        if (software is null)
        {
            return;
        }

        software.DeleteSubKeyTree(Combine(ClassesPath, ProgId), throwOnMissingSubKey: false);
        software.DeleteSubKeyTree(Combine(ApplicationsPath, ExecutableFileName), throwOnMissingSubKey: false);
        software.DeleteSubKeyTree(CapabilitiesPath, throwOnMissingSubKey: false);
        DeleteIfEmpty(software, ApplicationKeyPath);

        foreach (var extension in _extensions)
        {
            var openWithPath = Combine(ClassesPath, extension, OpenWithProgIdsName);
            using (var openWith = software.OpenSubKey(openWithPath, writable: true))
            {
                openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
            }

            // Ključevi koji su ostali prazni (napravio ih je Register) se brišu; ekstenzija sa tuđim vrednostima ostaje.
            DeleteIfEmpty(software, openWithPath);
            DeleteIfEmpty(software, Combine(ClassesPath, extension));
        }

        using var registered = software.OpenSubKey(RegisteredApplicationsPath, writable: true);
        registered?.DeleteValue(ApplicationName, throwOnMissingValue: false);
    }

    private void WriteOpenVerb(RegistryKey key)
    {
        using (var verb = key.CreateSubKey(OpenVerbPath))
        {
            verb.SetValue(MultiSelectModelValue, MultiSelectPlayer);
        }

        WriteDefault(key, OpenCommandPath, OpenCommand);
    }

    private static void WriteDefault(RegistryKey parent, string path, string value)
    {
        using var key = parent.CreateSubKey(path);
        key.SetValue(name: null, value);
    }

    private static void DeleteIfEmpty(RegistryKey parent, string path)
    {
        using (var key = parent.OpenSubKey(path))
        {
            if (key is null || key.SubKeyCount > 0 || key.ValueCount > 0)
            {
                return;
            }
        }

        parent.DeleteSubKey(path, throwOnMissingSubKey: false);
    }

    private static string Combine(params string[] parts) => string.Join('\\', parts);
}
