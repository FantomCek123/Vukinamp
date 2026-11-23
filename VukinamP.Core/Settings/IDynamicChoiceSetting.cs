namespace VukinamP.Core.Settings;

/// <summary>Opis podešavanja sa izborom iz spiska koji se zna tek dok program radi (<see cref="SettingValueKind.DynamicChoice"/>).</summary>
public interface IDynamicChoiceSetting : ISettingDefinition
{
    /// <summary>
    /// Ponuđene vrednosti sada (vrednost je <see cref="string"/>), po redosledu prikaza. Spisak uvek sadrži i
    /// <paramref name="currentValue"/>, i kad je ta vrednost trenutno nedostupna (npr. uređaj nije priključen), da
    /// je UI prikaže umesto da je tiho zameni.
    /// </summary>
    IReadOnlyList<SettingChoice> GetChoices(string currentValue);
}
