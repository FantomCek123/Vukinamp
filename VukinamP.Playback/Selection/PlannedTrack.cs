using VukinamP.Core.Playlists;
using VukinamP.Core.Tracks;
using VukinamP.Playback.Picking;

namespace VukinamP.Playback.Selection;

/// <summary>
/// Automatski izbor koji je već bio određen (sledeća pesma iz plejliste) kad je korisnik počeo da dodaje pesme u
/// queue. Kad se queue isprazni, pušta se baš ta pesma, a ne nov nasumičan izbor, pa queue samo "umeće" pesme u
/// plan. <see cref="CreditsAfter"/> su krediti deficit metoda posle tog izbora (queue ih ne menja).
/// </summary>
public sealed record PlannedTrack(TrackId TrackId, PlaylistId PlaylistId, PlaylistCredits CreditsAfter);
