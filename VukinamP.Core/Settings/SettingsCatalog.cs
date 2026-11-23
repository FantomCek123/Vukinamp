namespace VukinamP.Core.Settings;

/// <summary>
/// Skup svih definicija podešavanja programa. Sastavlja ga composition root iz definicija svake funkcije
/// (Playback, Audio, Sources, UI), a UI iz njega sam gradi dijalog. Ključevi su jedinstveni.
/// </summary>
public sealed class SettingsCatalog
{
    private readonly Dictionary<string, ISettingDefinition> _byKey;

    public SettingsCatalog(IEnumerable<ISettingDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        _byKey = new Dictionary<string, ISettingDefinition>(StringComparer.Ordinal);
        var groupsById = new Dictionary<string, SettingGroup>(StringComparer.Ordinal);

        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition, nameof(definitions));

            if (!_byKey.TryAdd(definition.Key, definition))
            {
                throw new ArgumentException($"Ključ podešavanja '{definition.Key}' se ponavlja.", nameof(definitions));
            }

            // Ista grupa mora biti opisana svuda isto, inače bi dijalog zavisio od redosleda definicija.
            if (groupsById.TryGetValue(definition.Group.Id, out var known))
            {
                if (known != definition.Group)
                {
                    throw new ArgumentException(
                        $"Grupa '{definition.Group.Id}' je različito opisana u podešavanjima '{definition.Key}' i ranijim.",
                        nameof(definitions));
                }
            }
            else
            {
                groupsById.Add(definition.Group.Id, definition.Group);
            }
        }

        Groups = [.. groupsById.Values.OrderBy(group => group.Order).ThenBy(group => group.Id, StringComparer.Ordinal)];
        Definitions =
        [
            .. _byKey.Values
                .OrderBy(definition => definition.Group.Order)
                .ThenBy(definition => definition.Group.Id, StringComparer.Ordinal)
                .ThenBy(definition => definition.Order)
                .ThenBy(definition => definition.Key, StringComparer.Ordinal),
        ];
    }

    /// <summary>Sve definicije: po grupi, pa po redosledu u grupi, pa po ključu.</summary>
    public IReadOnlyList<ISettingDefinition> Definitions { get; }

    /// <summary>Grupe koje imaju bar jedno podešavanje, po redosledu u dijalogu.</summary>
    public IReadOnlyList<SettingGroup> Groups { get; }

    public ISettingDefinition? Find(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _byKey.GetValueOrDefault(key);
    }

    public bool TryGet(string key, out ISettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (_byKey.TryGetValue(key, out var found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    public IReadOnlyList<ISettingDefinition> GetDefinitions(SettingGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return [.. Definitions.Where(definition => definition.Group.Id == group.Id)];
    }
}
