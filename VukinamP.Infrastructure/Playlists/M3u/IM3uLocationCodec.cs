using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Playlists.M3u;

/// <summary>
/// Prevodi jedan red M3U fajla u <see cref="MediaLocation"/> i nazad.
/// Nov izvor dodaje svoj codec, a čitač i pisač ostaju isti.
/// </summary>
public interface IM3uLocationCodec
{
    /// <param name="entry">Red bez razmaka na krajevima.</param>
    /// <param name="baseDirectory">Puna putanja foldera plejliste, za relativne putanje.</param>
    bool TryParse(string entry, string baseDirectory, [NotNullWhen(true)] out MediaLocation? location);

    /// <param name="baseDirectory">Puna putanja foldera plejliste, za relativne putanje.</param>
    bool TryFormat(MediaLocation location, string baseDirectory, [NotNullWhen(true)] out string? entry);
}
