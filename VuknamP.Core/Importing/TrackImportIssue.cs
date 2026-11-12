namespace VuknamP.Core.Importing;

/// <summary>Izvor koji nije dao pesme i razlog.</summary>
/// <param name="Source">Izvor kako je zadat (putanja, URL).</param>
/// <param name="Problem">Razlog.</param>
public sealed record TrackImportIssue(string Source, TrackImportProblem Problem);
