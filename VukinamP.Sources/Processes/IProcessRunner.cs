namespace VukinamP.Sources.Processes;

/// <summary>
/// Pokretanje spoljnog programa (yt-dlp, Deno). Iza interfejsa je zbog testova: logika alata i grešaka se proverava
/// bez pravih procesa.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Pokreće program i čeka kraj. Istek vremena nije izuzetak (<see cref="ProcessRunResult.TimedOut"/>); prekid
    /// pozivaoca gasi proces i baca <see cref="OperationCanceledException"/>. Program koji ne može da se pokrene baca
    /// <see cref="ProcessStartException"/>.
    /// </summary>
    Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default);
}
