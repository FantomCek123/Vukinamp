namespace VuknamP.UI.Visualization;

/// <summary>Jedan od vizualizatora u skupu (<see cref="VisualizerPresets"/>): ime, vrsta i kako se pravi.</summary>
/// <param name="Name">Opisno ime (za dnevnik i testove; korisnik ne bira vizualizatore).</param>
/// <param name="Family">Vrsta (npr. "Julia", "Tunnel", "Wireframe"), da se vidi raznovrsnost skupa.</param>
/// <param name="Create">Pravi vizualizator zadate širine i visine.</param>
public sealed record VisualizerDefinition(string Name, string Family, Func<int, int, IVisualizer> Create);
