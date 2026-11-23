namespace VukinamP.Core.Settings;

/// <summary>Opis podešavanja tipa izbor za UI (<see cref="SettingValueKind.Choice"/>).</summary>
public interface IChoiceSetting : ISettingDefinition
{
    /// <summary>Ponuđene vrednosti po redosledu prikaza.</summary>
    IReadOnlyList<SettingChoice> Choices { get; }
}
