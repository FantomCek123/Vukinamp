using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace VukinamP.Ffmpeg;

/// <summary>
/// Pokrenut FFmpeg (ili FFprobe) čiji se izlaz čita kao binarni tok (sirov zvuk ili slike). Greške programa (stderr)
/// se čitaju u pozadini, da proces ne stane na punom baferu, a čuva se samo poslednji deo, za log. Zatvaranje gasi
/// proces; i kad VukinamP padne, FFmpeg sam izlazi čim mu se zatvori izlaz.
/// </summary>
public sealed class FfmpegProcess : IDisposable
{
    /// <summary>Koliko teksta grešaka se čuva (poslednji deo).</summary>
    public const int MaxErrorTextLength = 4_096;

    /// <summary>Koliko se najviše čeka da ugašen proces izađe.</summary>
    public static readonly TimeSpan ExitWaitTimeout = TimeSpan.FromSeconds(2);

    private readonly Process _process;
    private readonly StringBuilder _errors = new();
    private readonly Lock _errorsGate = new();
    private bool _isDisposed;

    private FfmpegProcess(Process process)
    {
        _process = process;
    }

    /// <summary>Izlaz programa (stdout), binarni.</summary>
    public Stream Output => _process.StandardOutput.BaseStream;

    /// <summary>Poslednji deo onoga što je program napisao kao grešku.</summary>
    public string ErrorText
    {
        get
        {
            lock (_errorsGate)
            {
                return _errors.ToString().Trim();
            }
        }
    }

    /// <summary>Pokreće program bez prozora; argumenti idu kroz <c>ArgumentList</c> (bez ručnih navodnika).</summary>
    /// <exception cref="FfmpegUnavailableException">Program ne može da se pokrene.</exception>
    public static FfmpegProcess Start(string programPath, IReadOnlyList<string> arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programPath);
        ArgumentNullException.ThrowIfNull(arguments);

        var startInfo = new ProcessStartInfo(programPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(programPath) ?? string.Empty,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo };
        var result = new FfmpegProcess(process);
        process.ErrorDataReceived += result.OnErrorData;

        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            process.Dispose();
            throw new FfmpegUnavailableException($"Program '{programPath}' ne može da se pokrene: {exception.Message}", exception);
        }

        process.BeginErrorReadLine();
        return result;
    }

    /// <summary>
    /// Čita dok ne popuni <paramref name="buffer"/> ili izlaz ne dođe do kraja; vraća broj pročitanih bajtova (manje od
    /// traženog samo na kraju).
    /// </summary>
    public int ReadFully(Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            int read;
            try
            {
                read = Output.Read(buffer[total..]);
            }
            catch (IOException)
            {
                // Proces je ugašen usred čitanja: kraj izlaza.
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            if (read <= 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    /// <summary>Čeka kraj programa i vraća sve što je napisao na izlaz (za FFprobe).</summary>
    /// <returns>Izlaz i izlazni kod; null kad je isteklo vreme (proces je tada ugašen).</returns>
    public (string Output, int ExitCode)? ReadToEnd(TimeSpan timeout)
    {
        var output = new StreamReader(Output, Encoding.UTF8).ReadToEndAsync();
        if (!output.Wait(timeout) || !_process.WaitForExit(timeout))
        {
            Kill();
            return null;
        }

        // Dočitava i poslednje redove grešaka.
        _process.WaitForExit();
        return (output.Result, _process.ExitCode);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Kill();
        _process.ErrorDataReceived -= OnErrorData;
        _process.Dispose();
    }

    private void Kill()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(ExitWaitTimeout);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Proces je već izašao ili nije ni krenuo.
        }
    }

    private void OnErrorData(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is not { Length: > 0 } line)
        {
            return;
        }

        lock (_errorsGate)
        {
            _errors.AppendLine(line);
            if (_errors.Length > MaxErrorTextLength)
            {
                _errors.Remove(0, _errors.Length - MaxErrorTextLength);
            }
        }
    }
}
