namespace VukinamP.Playback.Player;

/// <summary>Komanda u redu kontrolera: ime (za log) i posao koji se izvršava na niti kontrolera.</summary>
internal sealed record PlayerCommand(string Name, Action Execute);
