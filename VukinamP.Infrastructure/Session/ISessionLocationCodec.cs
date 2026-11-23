using System.Diagnostics.CodeAnalysis;
using VukinamP.Core.Media;

namespace VukinamP.Infrastructure.Session;

/// <summary>
/// Prevodi <see cref="MediaLocation"/> u par (vrsta, vrednost) za JSON sesije i nazad.
/// Nov izvor dodaje svoj codec, a store sesije ostaje isti.
/// </summary>
public interface ISessionLocationCodec
{
    /// <summary>Oznaka vrste u JSON-u (npr. "file", "yt"); jedinstvena među codec-ima.</summary>
    string Kind { get; }

    bool TryFormat(MediaLocation location, [NotNullWhen(true)] out string? value);

    bool TryParse(string value, [NotNullWhen(true)] out MediaLocation? location);
}
