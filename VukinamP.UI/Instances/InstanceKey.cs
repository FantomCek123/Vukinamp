using System.Globalization;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace VukinamP.UI.Instances;

/// <summary>
/// Imena po kojima se instance programa prepoznaju: mutex (ko je prvi) i named pipe (kanal kojim druga instanca
/// predaje putanje prvoj).
/// </summary>
/// <remarks>
/// Ključ je korisnik i folder podataka: dve instance nad istim podacima bi jedna drugoj gazile sesiju i plejliste,
/// a prenosiva kopija sa svojim podacima (drugi folder) sme da radi uporedo sa instaliranom. Korisnik je u ključu jer
/// su imena pipe-ova zajednička za ceo računar (mutex u <c>Local\</c> važi samo za sesiju prijave).
/// </remarks>
public sealed record InstanceKey(string MutexName, string PipeName)
{
    private const string NamePrefix = "VukinamP-";
    private const string MutexNamespace = @"Local\";
    private const int HashBytes = 16;
    private const char Separator = '\n';

    /// <summary>Ključ za korisnika <paramref name="userId"/> (npr. SID) i folder podataka <paramref name="dataDirectory"/>.</summary>
    public static InstanceKey For(string dataDirectory, string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        // Windows ne razlikuje velika i mala slova u putanjama, a "C:\X\" i "C:\X" su isti folder.
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory)).ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userId + Separator + folder));
        var suffix = Convert.ToHexString(hash, 0, HashBytes).ToLower(CultureInfo.InvariantCulture);
        return new InstanceKey(MutexNamespace + NamePrefix + suffix, NamePrefix + suffix);
    }

    /// <summary>Ključ za trenutnog korisnika Windowsa.</summary>
    public static InstanceKey ForCurrentUser(string dataDirectory)
    {
        using var identity = WindowsIdentity.GetCurrent();
        return For(dataDirectory, identity.User?.Value ?? Environment.UserName);
    }
}
