namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Raspored indeksa u memoriji: stavke i imena su u blokovima stalne veličine, pa rast indeksa ne kopira sve iznova,
/// a već objavljen snimak i dalje važi dok se iza njega dodaju nove stavke.
/// </summary>
internal static class FileIndexLayout
{
    public const int EntryChunkShift = 16;
    public const int EntryChunkSize = 1 << EntryChunkShift;
    public const int EntryChunkMask = EntryChunkSize - 1;

    /// <summary>Blok imena je 1 MB; ime nikad ne prelazi granicu bloka, pa je položaj (blok, mesto) jedan broj.</summary>
    public const int NameChunkShift = 20;
    public const int NameChunkSize = 1 << NameChunkShift;
    public const int NameChunkMask = NameChunkSize - 1;

    /// <summary>Najviše blokova imena (položaj mora da stane u <see cref="int"/>).</summary>
    public const int MaxNameChunks = int.MaxValue >> NameChunkShift;

    /// <summary>Najviše stavki (oko 134 miliona; ograničava i čitanje oštećenog fajla).</summary>
    public const int MaxEntries = 1 << 27;

    public const char PathSeparator = '\\';
}
