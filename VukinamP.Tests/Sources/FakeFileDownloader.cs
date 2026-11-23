using System.Collections.Concurrent;
using VukinamP.Sources.Tools;

namespace VukinamP.Tests.Sources;

/// <summary>Lažno preuzimanje: sadržaj po adresi iz <see cref="Files"/>; nepoznata adresa je HTTP greška.</summary>
internal sealed class FakeFileDownloader : IFileDownloader
{
    public ConcurrentDictionary<Uri, byte[]> Files { get; } = new();

    public ConcurrentQueue<Uri> Calls { get; } = new();

    /// <summary>Ako je postavljen, svako preuzimanje čeka ovaj zadatak (testovi istovremenih zahteva).</summary>
    public Task? Gate { get; set; }

    public async Task DownloadAsync(Uri uri, string destinationPath, CancellationToken cancellationToken = default)
    {
        Calls.Enqueue(uri);

        if (Gate is { } gate)
        {
            await gate.WaitAsync(cancellationToken);
        }

        if (!Files.TryGetValue(uri, out var content))
        {
            throw new HttpRequestException($"404 za {uri}");
        }

        await File.WriteAllBytesAsync(destinationPath, content, cancellationToken);
    }
}
