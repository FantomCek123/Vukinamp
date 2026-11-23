namespace VukinamP.Core.Media;

/// <summary>
/// Da li je pesma koja se skida pre puštanja (YouTube) već na disku i koliko je skinuto. UI ga samo čita (oznake u
/// plejlisti, natpis "Downloading 45%"); sa bilo koje niti, brzo.
/// </summary>
public interface IMediaDownloadStatus
{
    /// <summary>Raste pri svakoj promeni (napredak, kraj skidanja, brisanje iz keša), pa UI crta samo kad se nešto promenilo.</summary>
    int Version { get; }

    MediaDownloadState GetState(MediaLocation location);
}
