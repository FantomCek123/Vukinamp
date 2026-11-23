namespace VukinamP.Sources.Processes;

/// <summary>Jedno pokretanje spoljnog programa: argumenti idu jedan po jedan (bez ručnog navodnika), izlaz je UTF-8.</summary>
public sealed record ProcessRunRequest
{
    public ProcessRunRequest(string fileName, IReadOnlyList<string> arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(arguments);

        FileName = fileName;
        Arguments = [.. arguments];
    }

    /// <summary>Puna putanja programa.</summary>
    public string FileName { get; }

    /// <summary>Argumenti, svaki kao poseban element (<c>ProcessStartInfo.ArgumentList</c>).</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Najduže trajanje; posle toga se proces gasi zajedno sa svim podprocesima. Null: bez ograničenja.</summary>
    public TimeSpan? Timeout
    {
        get;
        init
        {
            if (value is { } timeout)
            {
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
            }

            field = value;
        }
    }

    /// <summary>Promenljive okruženja koje se dodaju (ili zamenjuju) za ovaj proces.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>Radni folder; null je radni folder programa.</summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Poziva se za svaki red standardnog izlaza čim stigne (npr. napredak skidanja), na niti koja čita izlaz; ceo
    /// izlaz je i dalje u rezultatu. Null: izlaz se samo skuplja.
    /// </summary>
    public Action<string>? StandardOutputLine { get; init; }
}
