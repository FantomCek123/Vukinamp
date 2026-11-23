using System.Collections.Immutable;

namespace VukinamP.Core.Settings;

/// <summary>Obaveštenje o promeni podešavanja. Jedna primena (<see cref="ISettings.Apply"/>) daje jedno obaveštenje.</summary>
public sealed class SettingsChangedEventArgs : EventArgs
{
    public SettingsChangedEventArgs(IEnumerable<SettingChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        Changes = [.. changes];
        if (Changes.IsEmpty)
        {
            throw new ArgumentException("Obaveštenje mora imati bar jednu promenu.", nameof(changes));
        }
    }

    /// <summary>Samo vrednosti koje su se zaista promenile.</summary>
    public ImmutableArray<SettingChange> Changes { get; }

    /// <summary>Da li je podešavanje među promenjenima (poredi se po ključu).</summary>
    public bool Affects(ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return Changes.Any(change => change.Definition.Key == definition.Key);
    }
}
