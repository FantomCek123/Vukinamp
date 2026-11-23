namespace VukinamP.Core.Settings;

/// <summary>Vrsta vrednosti podešavanja; po njoj UI bira kontrolu za izmenu.</summary>
public enum SettingValueKind
{
    /// <summary>Uključeno ili isključeno (<see cref="BooleanSetting"/>).</summary>
    Boolean,

    /// <summary>Ceo broj u opsegu (<see cref="IntegerSetting"/>, <see cref="IIntegerSetting"/>).</summary>
    WholeNumber,

    /// <summary>Vremenski interval u opsegu (<see cref="DurationSetting"/>, <see cref="IDurationSetting"/>).</summary>
    Duration,

    /// <summary>Izbor jedne od ponuđenih vrednosti (<see cref="ChoiceSetting{T}"/>, <see cref="IChoiceSetting"/>).</summary>
    Choice,

    /// <summary>
    /// Izbor iz spiska koji se zna tek dok program radi, npr. audio uređaji (<see cref="DynamicChoiceSetting"/>,
    /// <see cref="IDynamicChoiceSetting"/>). Vrednost je tekst (Id), pa ostaje i kad ponuđene vrednosti trenutno nema.
    /// </summary>
    DynamicChoice,

    /// <summary>Spisak foldera (<see cref="FolderListSetting"/>, vrednost <see cref="FolderList"/>).</summary>
    FolderList,
}
