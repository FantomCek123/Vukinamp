using System.Text.Json;

namespace VukinamP.Core.Settings;

/// <summary>
/// Spisak foldera (npr. gde Ctrl+S čuva fajl). U JSON-u je niz stringova. Ispravan spisak ima pune putanje
/// (sa slovom diska ili mrežne), bez praznih i bez ponavljanja; da li folder postoji se ne proverava, jer disk može
/// da bude izvađen (USB), a folder se pravi kad zatreba.
/// </summary>
public abstract class FolderListSetting : SettingDefinition<FolderList>
{
    /// <summary>Najviše foldera u spisku.</summary>
    public const int MaxCount = 32;

    /// <summary>Najduža putanja (Windows dozvoljava duže, ali ovoliko je dovoljno za podešavanje).</summary>
    public const int MaxPathLength = 1024;

    protected FolderListSetting(
        string key,
        SettingGroup group,
        string displayName,
        string? description = null,
        int order = 0)
        : base(key, group, displayName, SettingValueKind.FolderList, FolderList.Empty, description, order)
    {
        EnsureDefaultIsValid();
    }

    public override SettingValidation Validate(FolderList value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Count > MaxCount)
        {
            return SettingValidation.Invalid($"At most {MaxCount} folders.");
        }

        for (var index = 0; index < value.Count; index++)
        {
            var folder = value[index];
            if (string.IsNullOrWhiteSpace(folder) || folder.Length > MaxPathLength || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                return SettingValidation.Invalid($"\"{folder}\" is not a valid folder.");
            }

            if (!Path.IsPathFullyQualified(folder))
            {
                return SettingValidation.Invalid($"\"{folder}\" is not a full path (for example D:\\Music).");
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                if (FolderList.IsSameFolder(value[earlier], folder))
                {
                    return SettingValidation.Invalid($"\"{folder}\" is in the list twice.");
                }
            }
        }

        return SettingValidation.Valid;
    }

    public override bool TryReadJson(JsonElement element, out FolderList value)
    {
        value = FolderList.Empty;
        if (element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var folders = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            folders.Add(item.GetString() ?? string.Empty);
        }

        value = FolderList.From(folders);
        return true;
    }

    public override void WriteJson(Utf8JsonWriter writer, FolderList value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStartArray();
        foreach (var folder in value)
        {
            writer.WriteStringValue(folder);
        }

        writer.WriteEndArray();
    }
}
