namespace VukinamP.Tests.Audio;

/// <summary>
/// Merenje alokacija na niti koja glumi audio nit.
/// </summary>
/// <remarks>
/// <para>
/// Telo se prvo izvrši nekoliko puta za zagrevanje: prvo izvršavanje metode prolazi kroz JIT i učitavanje tipova,
/// što ume da alocira, a od redosleda testova zavisi da li se to već desilo. Zagrevanje prolazi kroz iste grane.
/// </para>
/// <para>
/// Merenje se ponavlja do <see cref="MaxAttempts"/> puta i vraća najmanji rezultat. Dok paralelni testovi rade,
/// brojač runtime-a povremeno pokaže nekoliko desetina bajtova koje kod nije alocirao (videno i bez postepene
/// JIT kompilacije). Kod koji zaista alocira pri svakom pozivu alocira u svakom pokušaju, pa ga ovo i dalje hvata.
/// </para>
/// </remarks>
internal static class Allocations
{
    private const int MaxAttempts = 3;

    /// <summary>Najmanji broj bajtova koje je <paramref name="body"/> alocirao u <paramref name="iterations"/> izvršavanja.</summary>
    public static long Measure(Action<int> body, int warmupIterations, int iterations)
    {
        for (var i = 0; i < warmupIterations; i++)
        {
            body(i);
        }

        var least = long.MaxValue;
        for (var attempt = 0; attempt < MaxAttempts && least > 0; attempt++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < iterations; i++)
            {
                body(i);
            }

            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return least;
    }
}
