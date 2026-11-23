namespace VukinamP.Core.Media;

/// <summary>Stanje skidanja jedne pesme, za prikaz.</summary>
/// <param name="Phase">Faza.</param>
/// <param name="Progress">Skinuti deo (0–1) dok se skida, kad je veličina poznata; inače null.</param>
public readonly record struct MediaDownloadState(MediaDownloadPhase Phase, double? Progress = null)
{
    public static MediaDownloadState None { get; } = new(MediaDownloadPhase.None);
}
