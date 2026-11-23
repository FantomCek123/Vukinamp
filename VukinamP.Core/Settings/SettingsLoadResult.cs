using System.Collections.Immutable;

namespace VukinamP.Core.Settings;

/// <summary>Rezultat učitavanja podešavanja: ispravne zapamćene vrednosti, odakle su pročitane i šta je preskočeno.</summary>
public sealed record SettingsLoadResult
{
    public SettingsLoadResult(
        IReadOnlyDictionary<string, object> values,
        SettingsLoadSource source,
        IEnumerable<string> issues)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(issues);

        Values = values.ToImmutableDictionary(StringComparer.Ordinal);
        Source = source;
        Issues = [.. issues];
    }

    /// <summary>Samo proverene vrednosti, po ključu. Podešavanja kojih nema ovde ostaju podrazumevana.</summary>
    public ImmutableDictionary<string, object> Values { get; }

    public SettingsLoadSource Source { get; }

    /// <summary>Opisi problema za log (oštećen fajl, neispravne ili nepoznate vrednosti); prazno kad je sve u redu.</summary>
    public ImmutableArray<string> Issues { get; }
}
