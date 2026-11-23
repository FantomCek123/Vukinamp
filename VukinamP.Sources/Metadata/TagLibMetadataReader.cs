using VukinamP.Core.Metadata;

namespace VukinamP.Sources.Metadata;

/// <summary>
/// Metapodaci preko TagLibSharp-a: ID3 (MP3), MP4/M4A atomi, Vorbis komentari (FLAC), RIFF INFO (WAV). Trajanje dolazi
/// iz zaglavlja (kod VBR MP3 iz Xing/VBRI zaglavlja), bez dekodovanja zvuka.
/// </summary>
public sealed class TagLibMetadataReader : ITrackMetadataReader
{
    public static TagLibMetadataReader Instance { get; } = new();

    public TrackMetadata? Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            using var file = TagLib.File.Create(path, TagLib.ReadStyle.Average);
            var tag = file.Tag;

            return new TrackMetadata
            {
                Title = tag.Title,
                Artist = tag.JoinedPerformers is { Length: > 0 } performers ? performers : tag.JoinedAlbumArtists,
                Duration = file.Properties?.Duration,
            };
        }
        catch (Exception exception) when (exception is IOException
                                              or UnauthorizedAccessException
                                              or TagLib.CorruptFileException
                                              or TagLib.UnsupportedFormatException
                                              or ArgumentException
                                              or NotSupportedException)
        {
            return null;
        }
    }
}
