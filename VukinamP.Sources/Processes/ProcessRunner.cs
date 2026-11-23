using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace VukinamP.Sources.Processes;

/// <summary>
/// Pravo pokretanje procesa: argumenti preko <c>ArgumentList</c> (bez ručnog navodnika), UTF-8, oba toka se čitaju
/// asinhrono i uporedo (da se proces ne zaglavi na punom baferu), bez prozora. Istek vremena ili prekid gase ceo
/// stablo procesa (<c>Kill(entireProcessTree: true)</c>), jer yt-dlp pokreće Deno.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    /// <summary>Koliko se najviše čeka da ugašen proces zaista izađe i da se dočita ono što je napisao.</summary>
    public static readonly TimeSpan KillWaitTimeout = TimeSpan.FromSeconds(5);

    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly TimeProvider _timeProvider;

    public ProcessRunner(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process { StartInfo = CreateStartInfo(request) };
        Start(process, request.FileName);

        // Ulaz se odmah zatvara: program koji bi nešto pitao dobija kraj ulaza umesto da čeka zauvek.
        process.StandardInput.Close();

        // Čitanje bez tokena: posle gašenja procesa tokovi se sami završe, pa ostaje i izlaz do tog trenutka.
        var output = request.StandardOutputLine is { } onLine
            ? ReadLinesAsync(process.StandardOutput, onLine)
            : process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeout = request.Timeout is { } limit
            ? new CancellationTokenSource(limit, _timeProvider)
            : new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
            await Task.WhenAll(output, error).WaitAsync(linked.Token).ConfigureAwait(false);
            return new ProcessRunResult(process.ExitCode, await output.ConfigureAwait(false), await error.ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            await KillAsync(process).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var (partialOutput, partialError) = await CollectPartialAsync(output, error).ConfigureAwait(false);
            return new ProcessRunResult(ProcessRunResult.KilledExitCode, partialOutput, partialError, TimedOut: true);
        }
    }

    private static async Task<string> ReadLinesAsync(StreamReader reader, Action<string> onLine)
    {
        var text = new StringBuilder();
        while (await reader.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
        {
            text.AppendLine(line);
            onLine(line);
        }

        return text.ToString();
    }

    private static ProcessStartInfo CreateStartInfo(ProcessRunRequest request)
    {
        var startInfo = new ProcessStartInfo(request.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in request.Environment)
        {
            startInfo.Environment[name] = value;
        }

        if (request.WorkingDirectory is { } workingDirectory)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        return startInfo;
    }

    private static void Start(Process process, string fileName)
    {
        try
        {
            if (!process.Start())
            {
                throw new ProcessStartException($"Program {fileName} nije pokrenut.");
            }
        }
        catch (Win32Exception exception)
        {
            throw new ProcessStartException($"Program {fileName} nije mogao da se pokrene: {exception.Message}", exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new ProcessStartException($"Program {fileName} nije mogao da se pokrene: {exception.Message}", exception);
        }
    }

    private static async Task KillAsync(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Proces je već izašao.
        }
        catch (Win32Exception)
        {
            // Proces upravo izlazi ili nema prava; čeka se ispod.
        }

        try
        {
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(KillWaitTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Proces koji ni posle gašenja ne izlazi ne sme da zaglavi pozivaoca.
        }
    }

    private static async Task<(string Output, string Error)> CollectPartialAsync(Task<string> output, Task<string> error)
    {
        try
        {
            await Task.WhenAll(output, error).WaitAsync(KillWaitTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Neki podproces još drži tok; izlaz koji nije stigao se ne čeka.
        }
        catch (IOException)
        {
            // Tok je prekinut gašenjem.
        }

        return (GetText(output), GetText(error));
    }

    private static string GetText(Task<string> read) => read.IsCompletedSuccessfully ? read.Result : string.Empty;
}
