using Microsoft.Win32;
using VukinamP.UI.Shell;

namespace VukinamP.Tests.UI.Shell;

/// <summary>
/// Upis u registar, na privremenom ključu ispod <c>HKCU\Software\VukinamP.Tests</c> (pravo povezivanje korisnika se
/// ne dira).
/// </summary>
public sealed class FileAssociationRegistrarTests : IDisposable
{
    private const string TestsRoot = @"Software\VukinamP.Tests";
    private const string Executable = @"C:\Programi\VukinamP\VukinamP.exe";
    private static readonly string[] Extensions = [".mp3", ".flac"];

    private readonly string _softwarePath = TestsRoot + @"\" + Guid.NewGuid().ToString("N");

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_softwarePath, throwOnMissingSubKey: false);
        using var root = Registry.CurrentUser.OpenSubKey(TestsRoot);
        if (root is { SubKeyCount: 0, ValueCount: 0 })
        {
            Registry.CurrentUser.DeleteSubKey(TestsRoot, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Register_WritesOpenWithAndCapabilities()
    {
        var registrar = Create(Executable);

        registrar.Register();

        Assert.Equal("\"C:\\Programi\\VukinamP\\VukinamP.exe\" \"%1\"", Read(@"Classes\VukinamP.AudioFile\shell\open\command", null));
        Assert.Equal("Player", Read(@"Classes\VukinamP.AudioFile\shell\open", "MultiSelectModel"));
        Assert.Equal("\"C:\\Programi\\VukinamP\\VukinamP.exe\",0", Read(@"Classes\VukinamP.AudioFile\DefaultIcon", null));
        Assert.Equal("VukinamP", Read(@"Classes\Applications\VukinamP.exe", "FriendlyAppName"));
        Assert.Equal(registrar.OpenCommand, Read(@"Classes\Applications\VukinamP.exe\shell\open\command", null));
        Assert.Equal(string.Empty, Read(@"Classes\Applications\VukinamP.exe\SupportedTypes", ".flac"));
        Assert.Equal(string.Empty, Read(@"Classes\.mp3\OpenWithProgids", FileAssociationRegistrar.ProgId));
        Assert.Equal(FileAssociationRegistrar.ProgId, Read(@"VukinamP\Capabilities\FileAssociations", ".mp3"));
        Assert.Equal("VukinamP", Read(@"VukinamP\Capabilities", "ApplicationName"));
        Assert.Equal(_softwarePath + @"\VukinamP\Capabilities", Read("RegisteredApplications", "VukinamP"));
        Assert.True(registrar.IsRegistered());
    }

    [Fact]
    public void Register_DoesNotChangeDefaultProgram()
    {
        Write(@"Classes\.mp3", null, "Other.Player.mp3");

        Create(Executable).Register();

        Assert.Equal("Other.Player.mp3", Read(@"Classes\.mp3", null));
    }

    [Fact]
    public void NothingWritten_NotRegistered()
    {
        var registrar = Create(Executable);

        Assert.False(registrar.IsRegistered());
        Assert.False(registrar.HasAnyRegistration());
    }

    [Fact]
    public void ProgramMoved_NotRegisteredUntilRegisteredAgain()
    {
        Create(Executable).Register();
        var moved = Create(@"E:\VukinamP\VukinamP.exe");

        Assert.False(moved.IsRegistered());
        Assert.True(moved.HasAnyRegistration());

        moved.Register();
        Assert.True(moved.IsRegistered());
        Assert.Equal("\"E:\\VukinamP\\VukinamP.exe\" \"%1\"", Read(@"Classes\VukinamP.AudioFile\shell\open\command", null));
    }

    [Fact]
    public void NewExtension_NotRegisteredUntilRegisteredAgain()
    {
        Create(Executable).Register();

        var withMore = new FileAssociationRegistrar(Registry.CurrentUser, _softwarePath, Executable, [.. Extensions, ".wav"]);

        Assert.False(withMore.IsRegistered());
    }

    [Fact]
    public void Unregister_RemovesEverythingWritten()
    {
        var registrar = Create(Executable);
        registrar.Register();

        registrar.Unregister();

        using var software = Registry.CurrentUser.OpenSubKey(_softwarePath)!;
        Assert.Null(software.OpenSubKey(@"Classes\VukinamP.AudioFile"));
        Assert.Null(software.OpenSubKey(@"Classes\Applications\VukinamP.exe"));
        Assert.Null(software.OpenSubKey(@"Classes\.mp3"));
        Assert.Null(software.OpenSubKey("VukinamP"));
        Assert.Null(Read("RegisteredApplications", "VukinamP"));
        Assert.False(registrar.IsRegistered());
        Assert.False(registrar.HasAnyRegistration());
    }

    [Fact]
    public void Unregister_KeepsOtherPrograms()
    {
        Write(@"Classes\.mp3", null, "Other.Player.mp3");
        Write(@"Classes\.mp3\OpenWithProgids", "Other.Player.mp3", string.Empty);
        Write("RegisteredApplications", "Other Player", @"Software\Other\Capabilities");
        var registrar = Create(Executable);
        registrar.Register();

        registrar.Unregister();

        Assert.Equal("Other.Player.mp3", Read(@"Classes\.mp3", null));
        Assert.Equal(string.Empty, Read(@"Classes\.mp3\OpenWithProgids", "Other.Player.mp3"));
        Assert.Null(Read(@"Classes\.mp3\OpenWithProgids", FileAssociationRegistrar.ProgId));
        Assert.Equal(@"Software\Other\Capabilities", Read("RegisteredApplications", "Other Player"));
    }

    [Fact]
    public void Unregister_NothingWritten_NoError()
    {
        Create(Executable).Unregister();
    }

    [Fact]
    public void FileAssociations_AppliesOnlyWhenNeeded()
    {
        var notifications = 0;
        var associations = new FileAssociations(Create(Executable), () => notifications++, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        associations.OnStartup(isEnabled: false);
        Assert.Equal(0, notifications);
        Assert.False(Create(Executable).HasAnyRegistration());

        Assert.True(associations.Apply(isEnabled: true));
        Assert.True(associations.Apply(isEnabled: true));
        associations.OnStartup(isEnabled: true);
        Assert.Equal(1, notifications);
        Assert.True(Create(Executable).IsRegistered());

        Assert.True(associations.Apply(isEnabled: false));
        Assert.True(associations.Apply(isEnabled: false));
        Assert.Equal(2, notifications);
        Assert.False(Create(Executable).HasAnyRegistration());
    }

    [Fact]
    public void FileAssociations_StartupDisabled_KeepsOtherCopysRegistration()
    {
        Create(@"D:\Druga kopija\VukinamP.exe").Register();
        var associations = new FileAssociations(Create(Executable), () => { }, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        associations.OnStartup(isEnabled: false);

        Assert.True(Create(@"D:\Druga kopija\VukinamP.exe").IsRegistered());
    }

    // Upis iz vremena kad se program zvao VuknamP: nije tačan dok postoji, a novi upis ili brisanje ga uklanjaju.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LegacyRegistration_RemovedByRegisterAndUnregister(bool register)
    {
        WriteLegacyRegistration();
        var registrar = Create(Executable);
        registrar.Register();
        WriteLegacyRegistration();

        Assert.False(registrar.IsRegistered());
        Assert.True(registrar.HasAnyRegistration());

        if (register)
        {
            registrar.Register();
        }
        else
        {
            registrar.Unregister();
        }

        using var software = Registry.CurrentUser.OpenSubKey(_softwarePath)!;
        Assert.Null(software.OpenSubKey(@"Classes\VuknamP.AudioFile"));
        Assert.Null(software.OpenSubKey(@"Classes\Applications\VuknamP.exe"));
        Assert.Null(software.OpenSubKey("VuknamP"));
        Assert.Null(Read("RegisteredApplications", "VuknamP"));
        Assert.Null(Read(@"Classes\.mp3\OpenWithProgids", "VuknamP.AudioFile"));
        Assert.Equal(register, registrar.IsRegistered());
        Assert.Equal(register, registrar.HasAnyRegistration());
    }

    private void WriteLegacyRegistration()
    {
        Write(@"Classes\VuknamP.AudioFile\shell\open\command", null, "\"C:\\Stari\\VuknamP.exe\" \"%1\"");
        Write(@"Classes\Applications\VuknamP.exe", "FriendlyAppName", "VuknamP");
        Write(@"VuknamP\Capabilities\FileAssociations", ".mp3", "VuknamP.AudioFile");
        Write(@"Classes\.mp3\OpenWithProgids", "VuknamP.AudioFile", string.Empty);
        Write("RegisteredApplications", "VuknamP", _softwarePath + @"\VuknamP\Capabilities");
    }

    private FileAssociationRegistrar Create(string executable) =>
        new(Registry.CurrentUser, _softwarePath, executable, Extensions);

    private string? Read(string path, string? name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(_softwarePath + @"\" + path);
        return key?.GetValue(name) as string;
    }

    private void Write(string path, string? name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_softwarePath + @"\" + path);
        key.SetValue(name, value);
    }
}
