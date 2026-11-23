using VukinamP.Core.Media;

namespace VukinamP.Core.Tracks;

/// <summary>Jedna pesma: odakle se pušta i šta se zna o njoj. Metapodaci se menjaju preko <c>with</c>.</summary>
public sealed record Track
{
    public Track(MediaLocation location)
    {
        Location = location;
    }

    public MediaLocation Location
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    }

    public TrackId Id => Location.Id;

    /// <summary>Naslov iz metapodataka ili #EXTINF; prazan ako nije poznat.</summary>
    public string Title
    {
        get;
        init => field = value ?? string.Empty;
    } = string.Empty;

    /// <summary>Izvođač; prazan ako nije poznat.</summary>
    public string Artist
    {
        get;
        init => field = value ?? string.Empty;
    } = string.Empty;

    /// <summary>Trajanje; null ako još nije poznato.</summary>
    public TimeSpan? Duration
    {
        get;
        init
        {
            if (value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Trajanje ne može biti negativno.");
            }

            field = value;
        }
    }

    /// <summary>Naslov za prikaz: naslov iz metapodataka, a ako ga nema, ime iz lokacije.</summary>
    public string DisplayTitle => Title.Length > 0 ? Title : Location.DisplayName;
}
