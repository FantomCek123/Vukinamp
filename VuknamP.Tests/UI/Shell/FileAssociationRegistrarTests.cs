using Microsoft.Win32;
using VuknamP.UI.Shell;

namespace VuknamP.Tests.UI.Shell;

/// <summary>
/// Upis u registar, na privremenom ključu ispod <c>HKCU\Software\VuknamP.Tests</c> (pravo povezivanje korisnika se
/// ne dira).
/// </summary>
public sealed class FileAssociationRegistrarTests : IDisposable
{
    private const string TestsRoot = @"Software\VuknamP.Tests";
    private const string Executable = @"C:\Programi\VuknamP\VuknamP.exe";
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

        Assert.Equal("\"C:\\Programi\\VuknamP\\VuknamP.exe\" \"%1\"", Read(@"Classes\VuknamP.AudioFile\shell\open\command", null));
        Assert.Equal("Player", Read(@"Classes\VuknamP.AudioFile\shell\open", "MultiSelectModel"));
        Assert.Equal("\"C:\\Programi\\VuknamP\\VuknamP.exe\",0", Read(@"Classes\VuknamP.AudioFile\DefaultIcon", null));
        Assert.Equal("VuknamP", Read(@"Classes\Applications\VuknamP.exe", "FriendlyAppName"));
        Assert.Equal(registrar.OpenCommand, Read(@"Classes\Applications\VuknamP.exe\shell\open\command", null));
        Assert.Equal(string.Empty, Read(@"Classes\Applications\VuknamP.exe\SupportedTypes", ".flac"));
        Assert.Equal(string.Empty, Read(@"Classes\.mp3\OpenWithProgids", FileAssociationRegistrar.ProgId));
        Assert.Equal(FileAssociationRegistrar.ProgId, Read(@"VuknamP\Capabilities\FileAssociations", ".mp3"));
        Assert.Equal("VuknamP", Read(@"VuknamP\Capabilities", "ApplicationName"));
        Assert.Equal(_softwarePath + @"\VuknamP\Capabilities", Read("RegisteredApplications", "VuknamP"));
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
        var moved = Create(@"E:\VuknamP\VuknamP.exe");

        Assert.False(moved.IsRegistered());
        Assert.True(moved.HasAnyRegistration());

        moved.Register();
        Assert.True(moved.IsRegistered());
        Assert.Equal("\"E:\\VuknamP\\VuknamP.exe\" \"%1\"", Read(@"Classes\VuknamP.AudioFile\shell\open\command", null));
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
        Assert.Null(software.OpenSubKey(@"Classes\VuknamP.AudioFile"));
        Assert.Null(software.OpenSubKey(@"Classes\Applications\VuknamP.exe"));
        Assert.Null(software.OpenSubKey(@"Classes\.mp3"));
        Assert.Null(software.OpenSubKey("VuknamP"));
        Assert.Null(Read("RegisteredApplications", "VuknamP"));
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
        Create(@"D:\Druga kopija\VuknamP.exe").Register();
        var associations = new FileAssociations(Create(Executable), () => { }, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        associations.OnStartup(isEnabled: false);

        Assert.True(Create(@"D:\Druga kopija\VuknamP.exe").IsRegistered());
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
