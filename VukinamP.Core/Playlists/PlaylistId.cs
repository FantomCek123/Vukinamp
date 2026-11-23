using System.Globalization;

namespace VukinamP.Core.Playlists;

/// <summary>Trajni identitet plejliste; ne zavisi od imena ni od putanje M3U fajla.</summary>
public readonly record struct PlaylistId
{
    private const string GuidFormat = "D";

    public PlaylistId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("PlaylistId ne može biti prazan Guid.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>True samo za default(PlaylistId).</summary>
    public bool IsEmpty => Value == Guid.Empty;

    public static PlaylistId New() => new(Guid.NewGuid());

    public static PlaylistId Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return TryParse(text, out var id)
            ? id
            : throw new FormatException($"'{text}' nije ispravan PlaylistId.");
    }

    public static bool TryParse(string? text, out PlaylistId id)
    {
        id = default;

        if (!Guid.TryParse(text, out var value) || value == Guid.Empty)
        {
            return false;
        }

        id = new PlaylistId(value);
        return true;
    }

    public override string ToString() => Value.ToString(GuidFormat, CultureInfo.InvariantCulture);
}
