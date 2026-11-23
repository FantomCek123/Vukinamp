namespace VukinamP.Sources.Subtitles;

/// <summary>Rezultati pretrage (najbolji prvi) i servisi koji nisu odgovorili.</summary>
/// <param name="Failures">Ime servisa i razlog, za natpis i log.</param>
public sealed record SubtitleSearchOutcome(IReadOnlyList<SubtitleSearchResult> Results, IReadOnlyList<(string Provider, string Reason)> Failures);
