using System.Runtime.InteropServices;

namespace VukinamP.Sources.FileSearch.Index;

/// <summary>
/// Jedna stavka indeksa, 24 bajta: ime je u zajedničkom bazenu (UTF-8), a putanja se gradi preko roditelja, pa indeks
/// celog diska (oko 570.000 stavki) zauzima oko 35 MB umesto stotinak.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct FileIndexEntry
{
    /// <summary>Veličina fajla u bajtovima; −1 za foldere.</summary>
    public long Size;

    /// <summary>Stavka foldera u kome je; −1 za koren.</summary>
    public int Parent;

    /// <summary>Položaj imena u bazenu imena (<see cref="FileIndexLayout.NameChunkShift"/>).</summary>
    public int NameOffset;

    /// <summary>Vreme izmene u sekundama od 1970. (UTC); 0 kad nije poznato.</summary>
    public uint Modified;

    /// <summary>Dužina imena u bajtovima (UTF-8).</summary>
    public ushort NameLength;

    public FileIndexFlags Flags;

    public byte Reserved;
}
