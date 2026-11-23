namespace VukinamP.Core.Metadata;

/// <summary>Čita naslov, izvođača i trajanje iz lokalnog fajla. Sinhrono; poziva se sa pozadinske niti.</summary>
public interface ITrackMetadataReader
{
    /// <summary>Podaci iz fajla ili null kad fajl ne može da se pročita (nestao, oštećen, nepoznat format).</summary>
    TrackMetadata? Read(string path);
}
