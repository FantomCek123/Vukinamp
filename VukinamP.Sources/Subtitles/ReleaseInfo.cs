namespace VukinamP.Sources.Subtitles;

/// <summary>Šta se iz imena video fajla zna o filmu ili epizodi.</summary>
/// <param name="Title">Naziv filma ili serije.</param>
public sealed record ReleaseInfo(string Title, int? Year, int? Season, int? Episode);
