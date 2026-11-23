namespace VukinamP.Sources.Tools;

/// <summary>Preuzimanje fajla sa interneta; iza interfejsa zbog testova (alati se instaliraju bez mreže).</summary>
public interface IFileDownloader
{
    /// <summary>
    /// Preuzima <paramref name="uri"/> u <paramref name="destinationPath"/> (postojeći fajl se zamenjuje). Neuspeh
    /// (mreža, HTTP greška, prevelik fajl) je <see cref="IOException"/> ili <see cref="HttpRequestException"/>.
    /// </summary>
    Task DownloadAsync(Uri uri, string destinationPath, CancellationToken cancellationToken = default);
}
