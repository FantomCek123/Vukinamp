namespace VuknamP.Tests.Audio;

/// <summary>
/// Merenje alokacija na niti koja glumi audio nit. Telo se prvo izvrši nekoliko puta za zagrevanje: prvo izvršavanje
/// metode prolazi kroz JIT i učitavanje tipova, što ume da alocira, a od redosleda testova zavisi da li se to već
/// desilo. Zato zagrevanje mora da prođe kroz iste grane kao merenje.
/// </summary>
internal static class Allocations
{
    /// <summary>Broj bajtova koje je <paramref name="body"/> alocirao u <paramref name="iterations"/> izvršavanja.</summary>
    public static long Measure(Action<int> body, int warmupIterations, int iterations)
    {
        for (var i = 0; i < warmupIterations; i++)
        {
            body(i);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++)
        {
            body(i);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
