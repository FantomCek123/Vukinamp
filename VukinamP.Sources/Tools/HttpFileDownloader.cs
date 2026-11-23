namespace VukinamP.Sources.Tools;

/// <summary>
/// Preuzimanje preko HTTPS-a: u privremeni fajl (<c>.part</c>) koji se na kraju preimenuje, pa prekinuto preuzimanje
/// nikad ne ostavi nepotpun fajl pod pravim imenom. Veličina je ograničena, da pogrešan odgovor ne napuni disk.
/// </summary>
public sealed class HttpFileDownloader : IFileDownloader, IDisposable
{
    /// <summary>Najveći fajl koji se prihvata (Deno u ZIP-u ima oko 45 MB, yt-dlp oko 18 MB).</summary>
    public const long MaxFileSize = 512L * 1024 * 1024;

    /// <summary>Najduže trajanje jednog preuzimanja (spora veza).</summary>
    public static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(15);

    private const string PartialSuffix = ".part";
    private const int CopyBufferSize = 81920;

    // Opšte ime klijenta, bez podataka o korisniku.
    private const string UserAgent = "VukinamP";

    private readonly HttpClient _client;
    private readonly bool _ownsClient;

    public HttpFileDownloader()
        : this(CreateClient(), ownsClient: true)
    {
    }

    public HttpFileDownloader(HttpClient client)
        : this(client, ownsClient: false)
    {
    }

    private HttpFileDownloader(HttpClient client, bool ownsClient)
    {
        ArgumentNullException.ThrowIfNull(client);

        _client = client;
        _ownsClient = ownsClient;
    }

    public async Task DownloadAsync(Uri uri, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Alati se preuzimaju samo preko HTTPS-a.", nameof(uri));
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);

        var partialPath = destinationPath + PartialSuffix;
        try
        {
            using var response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.ContentLength > MaxFileSize)
            {
                throw new IOException($"Fajl {uri} je prevelik ({response.Content.Headers.ContentLength} B).");
            }

            var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                var target = new FileStream(partialPath, FileMode.Create, FileAccess.Write, FileShare.None, CopyBufferSize, useAsync: true);
                await using (target.ConfigureAwait(false))
                {
                    await CopyLimitedAsync(source, target, uri, timeout.Token).ConfigureAwait(false);
                }
            }

            File.Move(partialPath, destinationPath, overwrite: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            DeleteQuietly(partialPath);
            throw new IOException($"Preuzimanje {uri} je trajalo predugo.");
        }
        catch
        {
            DeleteQuietly(partialPath);
            throw;
        }
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _client.Dispose();
        }
    }

    private static async Task CopyLimitedAsync(Stream source, Stream target, Uri uri, CancellationToken cancellationToken)
    {
        var buffer = new byte[CopyBufferSize];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > MaxFileSize)
            {
                throw new IOException($"Fajl {uri} je prevelik.");
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
    }

    private static HttpClient CreateClient()
    {
        // Ukupno trajanje ograničava DownloadTimeout; klijent sam ne prekida dugo preuzimanje.
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Ostatak se briše pri sledećem preuzimanju (FileMode.Create).
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
