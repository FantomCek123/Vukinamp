namespace VukinamP.Infrastructure.Logging;

/// <summary>Fajl loga u folderu: putanja i vreme poslednjeg upisa (za brisanje najstarijih).</summary>
public readonly record struct LogFileInfo(string Path, DateTime LastWriteUtc);
