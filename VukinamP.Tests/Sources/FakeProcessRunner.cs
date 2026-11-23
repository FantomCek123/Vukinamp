using System.Collections.Concurrent;
using VukinamP.Sources.Processes;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Lažno pokretanje procesa. Podrazumevano ponašanje glumi alat čiji je "program" tekstualni fajl: <c>--version</c>
/// ispisuje sadržaj fajla, a fajl koji ne postoji ne može da se pokrene. Ostalo određuje <see cref="Handler"/>.
/// </summary>
internal sealed class FakeProcessRunner : IProcessRunner
{
    public const string VersionArgument = "--version";

    public ConcurrentQueue<ProcessRunRequest> Requests { get; } = new();

    /// <summary>Odgovor za pokretanja koja nisu provera verzije.</summary>
    public Func<ProcessRunRequest, CancellationToken, Task<ProcessRunResult>> Handler { get; set; }
        = (_, _) => Task.FromResult(new ProcessRunResult(0, string.Empty, string.Empty));

    /// <summary>Odgovor za proveru verzije; podrazumevano sadržaj fajla programa.</summary>
    public Func<ProcessRunRequest, ProcessRunResult> VersionHandler { get; set; }
        = request => new ProcessRunResult(0, File.ReadAllText(request.FileName), string.Empty);

    public int CountVersionChecks(string fileName)
        => Requests.Count(r => IsVersionCheck(r) && string.Equals(Path.GetFileName(r.FileName), fileName, StringComparison.OrdinalIgnoreCase));

    public int Count(Func<ProcessRunRequest, bool> predicate) => Requests.Count(predicate);

    public Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Enqueue(request);

        if (!File.Exists(request.FileName))
        {
            throw new ProcessStartException($"Nema programa {request.FileName}.");
        }

        return IsVersionCheck(request)
            ? Task.FromResult(VersionHandler(request))
            : Handler(request, cancellationToken);
    }

    public static bool IsVersionCheck(ProcessRunRequest request) => request.Arguments is [VersionArgument];
}
