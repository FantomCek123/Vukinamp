using VuknamP.Core.Engine;
using VuknamP.Core.Tracks;

namespace VuknamP.Playback.Player;

/// <summary>Pesma koja svira ili je pauzirana, i njen par u engine-u.</summary>
internal sealed record CurrentPlayback(Track Track, IEngineTrack EngineTrack);
