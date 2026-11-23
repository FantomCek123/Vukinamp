namespace VukinamP.Core.Importing;

/// <summary>Izvor koji nije dao pesme i razlog.</summary>
/// <param name="Source">Izvor kako je zadat (putanja, URL).</param>
/// <param name="Problem">Razlog.</param>
/// <param name="Detail">Poruka izvora (npr. greška yt-dlp-a), za poruku korisniku i log; null kad je nema.</param>
public sealed record TrackImportIssue(string Source, TrackImportProblem Problem, string? Detail = null);
