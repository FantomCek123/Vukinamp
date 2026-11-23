namespace VukinamP.Playback.TrackTransitions;

/// <summary>Kako se pesma nastavlja na sledeću.</summary>
public enum TrackTransitionMode
{
    /// <summary>Kraj pesme se stapa sa početkom sledeće (equal-power pretapanje).</summary>
    Crossfade,

    /// <summary>Sledeća pesma kreće odmah posle poslednjeg okvira prethodne, bez preklapanja i bez pauze.</summary>
    Gapless,
}
