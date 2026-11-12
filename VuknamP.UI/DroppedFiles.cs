namespace VuknamP.UI;

/// <summary>Putanje fajlova i foldera prevučenih iz Explorera (format <see cref="DataFormats.FileDrop"/>).</summary>
internal static class DroppedFiles
{
    public static bool HasFiles(IDataObject? data) => data?.GetDataPresent(DataFormats.FileDrop) == true;

    public static IReadOnlyList<string> GetPaths(IDataObject? data) =>
        data?.GetData(DataFormats.FileDrop) is string[] paths ? paths : [];
}
