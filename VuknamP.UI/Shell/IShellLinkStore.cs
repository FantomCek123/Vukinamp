namespace VuknamP.UI.Shell;

/// <summary>Čitanje, pisanje i brisanje Windows prečica (<c>.lnk</c>); iza interfejsa zbog testova.</summary>
public interface IShellLinkStore
{
    /// <summary>Putanja programa na koji prečica pokazuje; null kad prečice nema ili ne može da se pročita.</summary>
    string? ReadTarget(string linkPath);

    /// <summary>Pravi ili zamenjuje prečicu (folder se pravi ako ne postoji).</summary>
    void Write(string linkPath, string targetPath, string description);

    /// <summary>Briše prečicu ako postoji.</summary>
    void Delete(string linkPath);
}
