namespace VukinamP.Core.Settings;

/// <summary>Grupa podešavanja u dijalogu (npr. "Tranzicija"). Grupe se poređaju po <see cref="Order"/>.</summary>
public sealed record SettingGroup
{
    public SettingGroup(string id, string displayName, int order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        Id = id;
        DisplayName = displayName;
        Order = order;
    }

    /// <summary>Stabilan identifikator grupe (engleski, bez razmaka).</summary>
    public string Id { get; }

    public string DisplayName { get; }

    public int Order { get; }
}
