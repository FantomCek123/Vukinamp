using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Session;

/// <summary>Lokalni fajl: vrednost je puna putanja sa originalnim velikim i malim slovima.</summary>
public sealed class LocalFileSessionCodec : ISessionLocationCodec
{
    public string Kind => LocalFileLocation.Scheme;

    public bool TryFormat(MediaLocation location, [NotNullWhen(true)] out string? value)
    {
        value = (location as LocalFileLocation)?.Path;
        return value is not null;
    }

    public bool TryParse(string value, [NotNullWhen(true)] out MediaLocation? location)
    {
        location = null;

        // Sesija čuva samo pune putanje; relativna znači oštećen unos.
        if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
        {
            return false;
        }

        try
        {
            location = LocalFileLocation.FromPath(value);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
