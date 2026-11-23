namespace VukinamP.Core.Importing;

/// <summary>
/// Pronalazi pesme iz jednog izvora: lokalna putanja (fajl ili folder), kasnije YouTube video ili plejlista. Nov izvor
/// je nov uvoznik u lancu (<c>TrackImporterChain</c>); UI, kontroler i engine se ne menjaju.
/// </summary>
/// <remarks>
/// Očekivani neuspesi (izvor ne postoji, ne može da se pročita, nije podržan) idu u
/// <see cref="TrackImportResult.Issues"/>, ne kao izuzetak; izuzetak je samo prekid
/// (<see cref="OperationCanceledException"/>) i neispravan argument. Metapodaci koje izvor zna odmah (npr. yt-dlp)
/// mogu da dođu uz pesmu, a lokalni fajlovi se čitaju kasnije, u pozadini.
/// </remarks>
public interface ITrackImporter
{
    /// <summary>Da li uvoznik zna za ovu vrstu izvora. Samo po obliku teksta, bez čitanja diska ili mreže.</summary>
    bool CanImport(string source);

    /// <summary>Pesme iz izvora, po redosledu izvora.</summary>
    Task<TrackImportResult> ImportAsync(string source, CancellationToken cancellationToken = default);
}
