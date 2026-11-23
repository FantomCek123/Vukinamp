namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>Red iz M3U fajla koji nijedan codec nije prepoznao.</summary>
/// <param name="LineNumber">Broj reda, od 1.</param>
/// <param name="Text">Sadržaj reda bez razmaka na krajevima.</param>
public sealed record M3uSkippedEntry(int LineNumber, string Text);
