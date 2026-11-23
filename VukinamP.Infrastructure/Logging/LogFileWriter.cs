using System.Diagnostics;
using System.Text;
using System.Threading.Channels;

namespace VukinamP.Infrastructure.Logging;

/// <summary>
/// Upis poruka loga u fajl, u pozadini. Pozivalac samo stavi poruku u ograničen red i nikad ne čeka disk; kad je red
/// pun, poruka se odbacuje i broji, a broj izgubljenih se upiše čim upis ponovo krene.
/// </summary>
/// <remarks>
/// <para>
/// Posle svake grupe poruka bafer se prazni u operativni sistem, pa pad programa ne briše ono što je već upisano.
/// Fajl je otvoren za čitanje drugima (korisnik može da ga otvori dok program radi). Ako je fajl zauzet (druga
/// instanca programa) ili pun, upis ide u sledeći fajl istog dana; novog dana kreće nov fajl. Posle otvaranja fajla
/// brišu se najstariji fajlovi loga preko <see cref="FileLoggerOptions.MaxFileCount"/>; drugi fajlovi u folderu se ne
/// diraju.
/// </para>
/// <para>
/// Greška loga nikad ne izlazi pozivaocu: ako folder ili fajl ne mogu da se otvore (disk samo za čitanje, pun disk),
/// poruke se broje kao izgubljene, a novi pokušaj je posle <see cref="FileLoggerOptions.RetryDelay"/>.
/// </para>
/// </remarks>
public sealed class LogFileWriter : IDisposable
{
    // Koliko se fajlova istog dana proba pri jednom otvaranju (zauzeti ili puni), pre nego što se odustane do sledećeg pokušaja.
    private const int MaxOpenAttempts = 20;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly int NewLineByteCount = Utf8NoBom.GetByteCount(Environment.NewLine);

    private readonly FileLoggerOptions _options;
    private readonly TimeProvider _time;
    private readonly Channel<LogEntry> _channel;
    private readonly Task _loop;

    // Kako se pauzira provera u Flush dok upis ne stigne do poslednje poruke.
    private static readonly TimeSpan FlushPollInterval = TimeSpan.FromMilliseconds(5);

    // Poruke odbačene zbog punog reda (bilo koja nit).
    private long _dropped;

    // Primljene i obrađene poruke (za Flush).
    private long _accepted;
    private long _processed;
    private int _closed;
    private volatile string? _currentPath;

    // Samo nit upisa.
    private StreamWriter? _writer;
    private DateOnly _date;
    private int _index;
    private long _length;
    private long _lost;
    private DateTimeOffset _retryAt = DateTimeOffset.MinValue;

    public LogFileWriter(FileLoggerOptions options, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;
        _time = timeProvider ?? TimeProvider.System;
        _channel = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(options.QueueCapacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations = false,
        });
        _loop = Task.Run(RunAsync);
    }

    /// <summary>Fajl u koji se trenutno piše; null pre prvog upisa i kad fajl nije dostupan.</summary>
    public string? CurrentFilePath => _currentPath;

    /// <summary>Stavlja poruku u red za upis; ne čeka. Posle zatvaranja poruka se odbacuje.</summary>
    public void Write(in LogEntry entry)
    {
        if (_channel.Writer.TryWrite(entry))
        {
            Interlocked.Increment(ref _accepted);
        }
        else if (Volatile.Read(ref _closed) == 0)
        {
            Interlocked.Increment(ref _dropped);
        }
    }

    /// <summary>
    /// Čeka (najduže <paramref name="timeout"/>) da sve poruke primljene do ovog trenutka budu obrađene i predate
    /// operativnom sistemu; vraća da li je stiglo na vreme.
    /// </summary>
    public bool Flush(TimeSpan timeout)
    {
        var target = Interlocked.Read(ref _accepted);
        // Pravo vreme, ne TimeProvider: čeka se stvarni upis na disk.
        var start = Stopwatch.GetTimestamp();
        while (Interlocked.Read(ref _processed) < target)
        {
            if (_loop.IsCompleted || Stopwatch.GetElapsedTime(start) >= timeout)
            {
                return Interlocked.Read(ref _processed) >= target;
            }

            Thread.Sleep(FlushPollInterval);
        }

        return true;
    }

    /// <summary>
    /// Upisuje poruke koje čekaju (najduže <paramref name="timeout"/>) i zatvara fajl. Posle toga se ništa ne piše.
    /// Koristi se i pri padu programa, da poslednje poruke stignu na disk.
    /// </summary>
    public void Close(TimeSpan timeout)
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        _channel.Writer.TryComplete();
        try
        {
            _loop.Wait(timeout);
        }
        catch (AggregateException)
        {
            // Petlja ne baca izuzetke; ovo je samo zaštita da zatvaranje ne obori program.
        }
    }

    public void Dispose() => Close(_options.CloseTimeout);

    private async Task RunAsync()
    {
        var reader = _channel.Reader;
        try
        {
            while (await reader.WaitToReadAsync().ConfigureAwait(false))
            {
                var count = 0L;
                while (reader.TryRead(out var entry))
                {
                    WriteEntry(entry);
                    count++;
                }

                FlushFile();
                Interlocked.Add(ref _processed, count);
            }
        }
#pragma warning disable CA1031 // Log ne sme da obori program, ni nepredviđenom greškom.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Nema gde da se prijavi; poruke posle ovoga se gube.
        }
        finally
        {
            CloseFile();
        }
    }

    private void WriteEntry(in LogEntry entry)
    {
        var date = DateOnly.FromDateTime(entry.Timestamp.DateTime);
        if (!EnsureFile(date))
        {
            _lost++;
            return;
        }

        var lost = _lost + Interlocked.Exchange(ref _dropped, 0);
        if (lost > 0)
        {
            var lostEntry = LogEntryFormatter.CreateLostEntry(lost, entry.Timestamp);
            if (!WriteLine(LogEntryFormatter.Format(lostEntry)))
            {
                _lost = lost + 1;
                return;
            }

            _lost = 0;
        }

        if (!WriteLine(LogEntryFormatter.Format(entry)))
        {
            _lost++;
        }
    }

    // Otvoren fajl za dan poruke koji nije pun; nov fajl kad se dan promeni ili se fajl napuni.
    private bool EnsureFile(DateOnly date)
    {
        if (_writer is not null)
        {
            if (date == _date && _length < _options.MaxFileSize)
            {
                return true;
            }

            var nextIndex = date == _date ? _index + 1 : LogFileNames.FirstIndex;
            CloseFile();
            return Open(date, nextIndex);
        }

        return _time.GetUtcNow() >= _retryAt && Open(date, LogFileNames.FirstIndex);
    }

    private bool Open(DateOnly date, int firstIndex)
    {
        try
        {
            Directory.CreateDirectory(_options.Directory);
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return Fail();
        }

        for (var index = firstIndex; index < firstIndex + MaxOpenAttempts; index++)
        {
            var path = Path.Combine(_options.Directory, LogFileNames.Build(date, index));
            FileStream? stream = null;
            try
            {
                stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read | FileShare.Delete);
                if (stream.Length >= _options.MaxFileSize)
                {
                    stream.Dispose();
                    continue;
                }

                _length = stream.Length;
                _writer = new StreamWriter(stream, Utf8NoBom) { AutoFlush = false, NewLine = Environment.NewLine };
                stream = null;
                _date = date;
                _index = index;
                _currentPath = path;
                DeleteOldFiles(path);
                return true;
            }
            catch (IOException)
            {
                // Fajl drži druga instanca programa (ili drugi program); probaj sledeći.
                stream?.Dispose();
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                stream?.Dispose();
                return Fail();
            }
        }

        return Fail();
    }

    private bool Fail()
    {
        _retryAt = _time.GetUtcNow() + _options.RetryDelay;
        return false;
    }

    private bool WriteLine(string line)
    {
        try
        {
            _writer!.WriteLine(line);
            _length += Utf8NoBom.GetByteCount(line) + NewLineByteCount;
            return true;
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            // Pun disk ili nestao disk (USB): fajl se zatvara, a upis se ponovo pokušava kasnije.
            CloseFile();
            Fail();
            return false;
        }
    }

    private void FlushFile()
    {
        try
        {
            _writer?.Flush();
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            CloseFile();
            Fail();
        }
    }

    private void CloseFile()
    {
        var writer = _writer;
        _writer = null;
        _currentPath = null;
        try
        {
            writer?.Dispose();
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            // Ono što nije stiglo na disk je izgubljeno; fajl se svejedno zatvara.
        }
    }

    private void DeleteOldFiles(string currentPath)
    {
        try
        {
            var files = new DirectoryInfo(_options.Directory)
                .EnumerateFiles(LogFileNames.SearchPattern, SearchOption.TopDirectoryOnly)
                .Select(file => new LogFileInfo(file.FullName, file.LastWriteTimeUtc))
                .ToList();

            foreach (var path in LogFileNames.SelectForDeletion(files, _options.MaxFileCount, currentPath))
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception exception) when (IsFileError(exception))
                {
                    // Otvoren u drugom programu; briše se pri sledećem otvaranju.
                }
            }
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            // Čišćenje nije bitno za upis; pokušava se pri sledećem otvaranju.
        }
    }

    private static bool IsFileError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException;
}
