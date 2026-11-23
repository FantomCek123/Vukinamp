using VukinamP.Core.Tracks;

namespace VukinamP.Core.Media;

/// <summary>
/// Odakle se pesma pušta. Svaki izvor ima svoj podtip i sam određuje pravilo identiteta,
/// pa nov izvor ne menja <see cref="TrackId"/> ni plejliste.
/// </summary>
public abstract class MediaLocation : IEquatable<MediaLocation>
{
    /// <summary>Normalizovan identitet; dve lokacije sa istim Id-jem su ista pesma.</summary>
    public abstract TrackId Id { get; }

    /// <summary>Ime za prikaz kad pesma nema naslov iz metapodataka.</summary>
    public abstract string DisplayName { get; }

    public static bool operator ==(MediaLocation? left, MediaLocation? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(MediaLocation? left, MediaLocation? right) => !(left == right);

    public bool Equals(MediaLocation? other) => other is not null && Id == other.Id;

    public override bool Equals(object? obj) => Equals(obj as MediaLocation);

    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => Id.Value;
}
