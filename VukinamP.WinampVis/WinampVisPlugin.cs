namespace VukinamP.WinampVis;

/// <summary>Jedan Winamp vizualizacioni dodatak (<c>vis_*.dll</c> u folderu Plugins instaliranog Winampa).</summary>
/// <param name="FileName">Ime fajla (npr. <c>vis_milk2.dll</c>); po njemu se pamti izbor.</param>
/// <param name="FilePath">Puna putanja fajla.</param>
/// <param name="Name">Ime za meni (npr. "MilkDrop 2").</param>
public sealed record WinampVisPlugin(string FileName, string FilePath, string Name);
