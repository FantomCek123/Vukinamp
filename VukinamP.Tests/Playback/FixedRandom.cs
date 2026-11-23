namespace VukinamP.Tests.Playback;

/// <summary>Predvidiv izvor "slučajnosti": indeks bira zadata funkcija od broja kandidata.</summary>
internal sealed class FixedRandom(Func<int, int> choose) : Random
{
    public static FixedRandom First { get; } = new(_ => 0);

    public static FixedRandom Last { get; } = new(count => count - 1);

    public override int Next(int maxValue) => choose(maxValue);
}
