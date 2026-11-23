using System.Globalization;
using System.Text;
using VukinamP.Sources.FileSearch;

namespace VukinamP.UI.SearchWindow;

/// <summary>Tekstovi prozora "Search" (naslov, statusna traka, kolone Size i Date Modified), kao u Everything-u.</summary>
public static class SearchText
{
    public const string WindowTitle = "VukinamP Search";

    private const string TitleSeparator = " - ";
    private const string OneObject = "1 object";
    private const string OneObjectSelected = "1 object selected";
    private const string WaitingForEverythingText = "Waiting for Everything…";
    private const string LoadingIndexText = "Loading the index…";
    private const int BytesPerKilobyte = 1024;

    private static readonly CompositeFormat ObjectsFormat = CompositeFormat.Parse("{0:N0} objects");
    private static readonly CompositeFormat ObjectsSelectedFormat = CompositeFormat.Parse("{0:N0} objects selected");
    private static readonly CompositeFormat SelectionSizeFormat = CompositeFormat.Parse("{0}, {1}");
    private static readonly CompositeFormat KilobytesFormat = CompositeFormat.Parse("{0:N0} KB");
    private static readonly CompositeFormat IndexingFormat = CompositeFormat.Parse("Indexing… {0:N0}");
    private static readonly CompositeFormat BytesFormat = CompositeFormat.Parse("{0:N0} bytes");
    private static readonly CompositeFormat UnitFormat = CompositeFormat.Parse("{0:0.##} {1}");
    private static readonly string[] Units = ["KB", "MB", "GB", "TB"];

    /// <summary>Naslov prozora: tekst pretrage, pa naziv ("abba - VukinamP Search"), kao u Everything-u.</summary>
    public static string FormatTitle(string? searchText) =>
        string.IsNullOrWhiteSpace(searchText) ? WindowTitle : searchText.Trim() + TitleSeparator + WindowTitle;

    /// <summary>"1 object", "16,210 objects".</summary>
    public static string FormatObjectCount(int count) =>
        count == 1 ? OneObject : string.Format(CultureInfo.CurrentCulture, ObjectsFormat, count);

    /// <summary>"3 objects selected, 12.4 MB"; veličina se izostavlja kad nije poznata (npr. samo folderi).</summary>
    public static string FormatSelection(int count, long? bytes)
    {
        var selected = count == 1 ? OneObjectSelected : string.Format(CultureInfo.CurrentCulture, ObjectsSelectedFormat, count);
        return bytes is { } size and > 0
            ? string.Format(CultureInfo.CurrentCulture, SelectionSizeFormat, selected, FormatBytes(size))
            : selected;
    }

    /// <summary>Kolona Size: kilobajti zaokruženi naviše ("4,513 KB"), kao u Everything-u; prazno za foldere.</summary>
    public static string FormatSize(long? size) => size is { } bytes and >= 0
        ? string.Format(CultureInfo.CurrentCulture, KilobytesFormat, (bytes + BytesPerKilobyte - 1) / BytesPerKilobyte)
        : string.Empty;

    /// <summary>Kolona Date Modified: lokalno vreme, kratak datum i vreme po podešavanjima Windowsa.</summary>
    public static string FormatDate(DateTime? modifiedUtc) =>
        modifiedUtc is { } value ? DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : string.Empty;

    /// <summary>Veličina izbora: "512 bytes", "4.36 MB".</summary>
    public static string FormatBytes(long bytes)
    {
        if (bytes < BytesPerKilobyte)
        {
            return string.Format(CultureInfo.CurrentCulture, BytesFormat, bytes);
        }

        double value = bytes;
        var unit = -1;
        while (value >= BytesPerKilobyte && unit < Units.Length - 1)
        {
            value /= BytesPerKilobyte;
            unit++;
        }

        return string.Format(CultureInfo.CurrentCulture, UnitFormat, value, Units[unit]);
    }

    /// <summary>Stanje izvora u statusnoj traci; prazno kad je spreman.</summary>
    public static string FormatStatus(FileSearchStatus? status) => status switch
    {
        { Backend: FileSearchBackend.Everything, State: not FileSearchState.Ready } => WaitingForEverythingText,
        { State: FileSearchState.Loading } => LoadingIndexText,
        { State: FileSearchState.Indexing } s => string.Format(CultureInfo.CurrentCulture, IndexingFormat, s.IndexedCount),
        _ => string.Empty,
    };

    /// <summary>Filter u statusnoj traci; prazno za "Everything" (bez filtera).</summary>
    public static string FormatFilter(FileSearchFilter filter) =>
        filter == FileSearchFilter.Everything ? string.Empty : FileSearchFilters.GetDisplayName(filter);
}
