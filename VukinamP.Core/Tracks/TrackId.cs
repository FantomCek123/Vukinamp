namespace VukinamP.Core.Tracks;

/// <summary>
/// Trajni identitet pesme u obliku "šema:ključ" (npr. "file:c:\music\a.mp3", "yt:dQw4w9WgXcQ").
/// Pravi ga <see cref="Media.MediaLocation"/>, koji zna kako se njegov ključ normalizuje.
/// </summary>
public readonly record struct TrackId
{
    private const char SchemeSeparator = ':';

    // null samo za default(TrackId); poređenje je ordinalno.
    private readonly string? _value;

    private TrackId(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public bool IsEmpty => _value is null;

    public string Scheme => IsEmpty ? string.Empty : Value[..Value.IndexOf(SchemeSeparator, StringComparison.Ordinal)];

    /// <summary>Pravi Id od šeme i već normalizovanog ključa.</summary>
    public static TrackId Create(string scheme, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        ArgumentException.ThrowIfNullOrEmpty(key);

        if (scheme.Contains(SchemeSeparator, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Šema ne sme da sadrži '{SchemeSeparator}'.", nameof(scheme));
        }

        return new TrackId(string.Concat(scheme, SchemeSeparator.ToString(), key));
    }

    /// <summary>Čita Id sačuvan preko <see cref="Value"/> (sesija, keš).</summary>
    public static TrackId Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return TryParse(text, out var id)
            ? id
            : throw new FormatException($"'{text}' nije ispravan TrackId (očekivano \"šema:ključ\").");
    }

    public static bool TryParse(string? text, out TrackId id)
    {
        id = default;

        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var separatorIndex = text.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        var hasScheme = separatorIndex > 0 && !string.IsNullOrWhiteSpace(text[..separatorIndex]);
        var hasKey = separatorIndex < text.Length - 1;

        if (!hasScheme || !hasKey)
        {
            return false;
        }

        id = new TrackId(text);
        return true;
    }

    public override string ToString() => Value;
}
