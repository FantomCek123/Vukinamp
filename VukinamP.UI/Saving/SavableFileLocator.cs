using VukinamP.Core.Media;
using VukinamP.Core.Tracks;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.VideoWindow;

namespace VukinamP.UI.Saving;

/// <summary>
/// Koji fajl Ctrl+S kopira za pesmu: lokalni fajl takav kakav je (isto ime), a YouTube pesma fajl iz keša pod imenom
/// "Izvođač - Naslov" (ime u kešu je VideoId). Pesma čiji fajl ne postoji (YouTube još nije skinut, fajl obrisan)
/// nema šta da se sačuva.
/// </summary>
public sealed class SavableFileLocator
{
    private readonly Func<string, string>? _youTubeAudioPath;
    private readonly Func<string, bool> _exists;

    /// <param name="youTubeAudioPath">Putanja zvuka YouTube videa u kešu (po VideoId-u); bez nje YouTube pesme nemaju fajl.</param>
    /// <param name="exists">Da li fajl postoji (za testove); podrazumevano <see cref="File.Exists(string)"/>.</param>
    public SavableFileLocator(Func<string, string>? youTubeAudioPath, Func<string, bool>? exists = null)
    {
        _youTubeAudioPath = youTubeAudioPath;
        _exists = exists ?? File.Exists;
    }

    /// <summary>Fajl pesme; null kad pesme nema ili njen fajl ne postoji.</summary>
    public SavableFile? Find(Track? track)
    {
        switch (track?.Location)
        {
            case LocalFileLocation local when _exists(local.Path):
                return new SavableFile(local.Path, Path.GetFileName(local.Path));

            case YouTubeLocation youTube when _youTubeAudioPath is not null:
                var path = _youTubeAudioPath(youTube.VideoId);
                if (!_exists(path))
                {
                    return null;
                }

                var name = SnapshotFileName.Clean(TrackRowText.GetName(track));
                return new SavableFile(path, (name.Length > 0 ? name : youTube.VideoId) + Path.GetExtension(path));

            default:
                return null;
        }
    }
}
