namespace VukinamP.Playback.Session;

/// <summary>Gornji levi ugao prozora na ekranu, u pikselima ekrana (Windows koordinate, mogu biti negativne).</summary>
public sealed record WindowPoint(int X, int Y)
{
    /// <summary>Najveća apsolutna koordinata koja se prihvata pri čitanju (više monitora zajedno je daleko manje).</summary>
    public const int MaxCoordinate = 1_000_000;

    public static bool IsValid(int x, int y) => Math.Abs(x) <= MaxCoordinate && Math.Abs(y) <= MaxCoordinate;
}
