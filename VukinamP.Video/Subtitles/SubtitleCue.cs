namespace VukinamP.Video.Subtitles;

/// <summary>Jedan titl: tekst (redovi odvojeni sa <c>\n</c>, bez oznaka formata) koji se vidi od početka do kraja.</summary>
public sealed record SubtitleCue(TimeSpan Start, TimeSpan End, string Text);
