using System.IO.Compression;

namespace VukinamP.Sources.Subtitles;

/// <summary>
/// Zajedničko za servise titlova: zahtev sa ograničenom veličinom odgovora, raspakivanje gzip-a i greške kao
/// <see cref="SubtitleServiceException"/>.
/// </summary>
internal static class SubtitleHttp
{
    /// <summary>Najveći odgovor servisa (spisak rezultata ili spakovan titl).</summary>
    public const long MaxResponseBytes = 8L * 1024 * 1024;

    /// <summary>Najveći raspakovan titl (kao i za fajl na disku).</summary>
    public const long MaxSubtitleBytes = 16L * 1024 * 1024;

    private const int CopyBufferSize = 81920;

    public static async Task<byte[]> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new SubtitleServiceException($"{request.RequestUri?.Host} je odgovorio {(int)response.StatusCode} ({response.ReasonPhrase}).");
            }

            if (response.Content.Headers.ContentLength > MaxResponseBytes)
            {
                throw new SubtitleServiceException($"Odgovor {request.RequestUri?.Host} je prevelik.");
            }

            var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                return await ReadLimitedAsync(source, MaxResponseBytes, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (HttpRequestException exception)
        {
            throw new SubtitleServiceException($"{request.RequestUri?.Host} nije dostupan: {exception.Message}", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SubtitleServiceException($"{request.RequestUri?.Host} ne odgovara (isteklo vreme).", exception);
        }
        catch (IOException exception)
        {
            throw new SubtitleServiceException($"Veza sa {request.RequestUri?.Host} je prekinuta: {exception.Message}", exception);
        }
    }

    public static Task<byte[]> GetAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        return SendAndDisposeAsync(client, request, cancellationToken);
    }

    /// <summary>Raspakuje gzip (servisi daju titlove kao <c>.gz</c>); ostalo vraća kakvo jeste.</summary>
    public static byte[] Unpack(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (content is not [0x1F, 0x8B, ..])
        {
            return content;
        }

        try
        {
            using var input = new MemoryStream(content);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            return ReadLimitedAsync(gzip, MaxSubtitleBytes, CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (InvalidDataException exception)
        {
            throw new SubtitleServiceException("Skinut titl nije ispravan gzip.", exception);
        }
    }

    private static async Task<byte[]> SendAndDisposeAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            return await SendAsync(client, request, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<byte[]> ReadLimitedAsync(Stream source, long limit, CancellationToken cancellationToken)
    {
        using var target = new MemoryStream();
        var buffer = new byte[CopyBufferSize];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (target.Length + read > limit)
            {
                throw new SubtitleServiceException("Odgovor servisa titlova je prevelik.");
            }

            target.Write(buffer, 0, read);
        }

        return target.ToArray();
    }
}
