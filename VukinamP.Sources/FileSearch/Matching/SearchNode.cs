namespace VukinamP.Sources.FileSearch.Matching;

/// <summary>Deo sastavljenog upita (termin, "i", "ili", "ne", filter). Nema stanja, pa ga dele sve niti pretrage.</summary>
internal abstract class SearchNode
{
    public abstract bool IsMatch(MatchCandidate candidate);
}
