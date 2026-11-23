namespace VukinamP.Playback.Normalization;

/// <summary>Na šta se izjednačava glasnoća sledeće pesme.</summary>
public enum NormalizationMode
{
    /// <summary>
    /// Na glasnoću pesme koja je svirala pre nje, kako se čula (zahtev korisnika posle koraka 34): posle tihe pesme i
    /// sledeća je tiha, bez obzira na žanr, pa nema naglog skoka jačine.
    /// </summary>
    MatchPrevious,

    /// <summary>Svaka pesma na isti cilj u LUFS (<see cref="NormalizationOptions.TargetLoudness"/>).</summary>
    Target,
}
