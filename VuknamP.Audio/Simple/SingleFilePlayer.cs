using System.Runtime.InteropServices;
using NAudio.Wave;
using VuknamP.Audio.Decoding;
using VuknamP.Audio.Output;

namespace VuknamP.Audio.Simple;

/// <summary>
/// Minimalni plejer iz koraka 11: jedan lokalni fajl, Play/Pause/Stop, služi za ručnu proveru formata.
/// Zamenjuje ga engine sa deck-ovima i mikserom (koraci 12–14), iza <c>IPlaybackEngine</c>-a.
/// </summary>
/// <remarks>
/// <para>
/// Komande (<see cref="OpenAsync"/>, <see cref="Play"/>, <see cref="Pause"/>, <see cref="Stop"/>, <see cref="Dispose"/>)
/// se zovu sa jedne niti, jedna po jedna. Svojstva smeju da se čitaju sa bilo koje niti.
/// </para>
/// <para>
/// <see cref="StateChanged"/> posle komande stiže na niti pozivaoca, a posle kraja pesme (<see cref="PlaybackEnded"/>)
/// na niti audio izlaza, pa UI sam prelazi na UI nit.
/// </para>
/// </remarks>
public sealed class SingleFilePlayer : IDisposable
{
    private readonly Func<IWavePlayer> _outputFactory;
    private readonly Lock _gate = new();

    private WaveStream? _reader;
    private IWavePlayer? _output;
    private string? _filePath;
    private SingleFilePlayerState _state;
    private bool _stopRequested;
    private bool _isDisposed;

    /// <summary>Plejer na podrazumevanom Windows audio uređaju.</summary>
    public SingleFilePlayer()
        : this(WasapiOutputFactory.CreateDefault)
    {
    }

    /// <param name="outputFactory">Pravi audio izlaz za svaki otvoreni fajl (u testovima lažni izlaz).</param>
    public SingleFilePlayer(Func<IWavePlayer> outputFactory)
    {
        ArgumentNullException.ThrowIfNull(outputFactory);

        _outputFactory = outputFactory;
    }

    /// <summary>Promena stanja (komanda, kraj pesme, greška).</summary>
    public event EventHandler? StateChanged;

    /// <summary>Pesma je stala sama (kraj ili greška); stanje je tada već <see cref="SingleFilePlayerState.Stopped"/>.</summary>
    public event EventHandler<PlaybackEndedEventArgs>? PlaybackEnded;

    public SingleFilePlayerState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>Putanja otvorenog fajla; <see langword="null"/> ako nijedan nije otvoren.</summary>
    public string? FilePath
    {
        get
        {
            lock (_gate)
            {
                return _filePath;
            }
        }
    }

    /// <summary>
    /// Dokle je fajl dekodovan. Prednjači pred onim što se čuje za kašnjenje izlaza
    /// (<see cref="WasapiOutputFactory.DefaultLatencyMilliseconds"/>); tačna pozicija dolazi sa deck-ovima.
    /// </summary>
    public TimeSpan Position => CurrentReader()?.CurrentTime ?? TimeSpan.Zero;

    /// <summary>Trajanje koje prijavljuje dekoder (kod VBR MP3 približno).</summary>
    public TimeSpan Duration => CurrentReader()?.TotalTime ?? TimeSpan.Zero;

    /// <summary>
    /// Otvara fajl i audio izlaz (u pozadini, jer je to I/O) i staje na početak, bez puštanja.
    /// Prethodni fajl se zatvara tek kad novi uspe da se otvori.
    /// </summary>
    /// <exception cref="AudioFileOpenException">Fajl ne postoji, format nije podržan ili fajl ne može da se pročita.</exception>
    /// <exception cref="AudioOutputException">Audio izlaz ne može da se otvori.</exception>
    public async Task OpenAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ThrowIfDisposed();

        // Bez ConfigureAwait(false): nastavak ostaje na niti pozivaoca, kao i ostale komande.
        var (reader, output) = await Task.Run(() => CreateChain(path), cancellationToken);

        if (_isDisposed || cancellationToken.IsCancellationRequested)
        {
            output.Dispose();
            reader.Dispose();
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
        }

        CloseCurrent();
        output.PlaybackStopped += OnOutputStopped;

        lock (_gate)
        {
            _reader = reader;
            _output = output;
            _filePath = path;
            _state = SingleFilePlayerState.Stopped;
            _stopRequested = false;
        }

        OnStateChanged();
    }

    /// <summary>Pušta od trenutne pozicije. Bez otvorenog fajla ili kad već svira ne radi ništa.</summary>
    public void Play()
    {
        ThrowIfDisposed();

        IWavePlayer output;
        lock (_gate)
        {
            if (_output is null || _state == SingleFilePlayerState.Playing)
            {
                return;
            }

            output = _output;
            _stopRequested = false;
        }

        output.Play();
        SetState(SingleFilePlayerState.Playing);
    }

    /// <summary>Pauzira; pozicija ostaje. Ako ne svira, ne radi ništa.</summary>
    public void Pause()
    {
        ThrowIfDisposed();

        IWavePlayer output;
        lock (_gate)
        {
            if (_output is null || _state != SingleFilePlayerState.Playing)
            {
                return;
            }

            output = _output;
        }

        output.Pause();
        SetState(SingleFilePlayerState.Paused);
    }

    /// <summary>Zaustavlja i vraća na početak. Ako već stoji, ne radi ništa.</summary>
    public void Stop()
    {
        ThrowIfDisposed();

        IWavePlayer output;
        lock (_gate)
        {
            if (_output is null || _state is SingleFilePlayerState.Stopped or SingleFilePlayerState.Empty)
            {
                return;
            }

            output = _output;
            _stopRequested = true;
        }

        // Izlaz može da javi PlaybackStopped još dok traje Stop (sa svoje niti), pa se ovde ne drži brava.
        output.Stop();

        lock (_gate)
        {
            if (_reader is not null)
            {
                _reader.Position = 0;
            }

            _state = SingleFilePlayerState.Stopped;
        }

        OnStateChanged();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        CloseCurrent();
    }

    private (WaveStream Reader, IWavePlayer Output) CreateChain(string path)
    {
        var reader = AudioFileOpener.Open(path);
        IWavePlayer? output = null;

        try
        {
            output = _outputFactory();
            output.Init(reader);
            return (reader, output);
        }
        catch (Exception exception) when (exception is COMException or ArgumentException or InvalidOperationException)
        {
            output?.Dispose();
            reader.Dispose();
            throw new AudioOutputException("Audio izlaz nije mogao da se otvori.", exception);
        }
        catch
        {
            output?.Dispose();
            reader.Dispose();
            throw;
        }
    }

    private void OnOutputStopped(object? sender, StoppedEventArgs e)
    {
        lock (_gate)
        {
            // Poruka zatvorenog izlaza.
            if (_output is null || _reader is null || !ReferenceEquals(sender, _output))
            {
                return;
            }

            // Ručni Stop sam sređuje stanje.
            if (_stopRequested)
            {
                _stopRequested = false;
                return;
            }

            // Zakasnela poruka, a pesma je u međuvremenu ponovo puštena.
            if (_output.PlaybackState != PlaybackState.Stopped)
            {
                return;
            }

            _reader.Position = 0;
            _state = SingleFilePlayerState.Stopped;
        }

        OnStateChanged();
        PlaybackEnded?.Invoke(this, new PlaybackEndedEventArgs(e.Exception));
    }

    private void CloseCurrent()
    {
        IWavePlayer? output;
        WaveStream? reader;
        lock (_gate)
        {
            output = _output;
            reader = _reader;
            _output = null;
            _reader = null;
            _filePath = null;
            _state = SingleFilePlayerState.Empty;
        }

        if (output is not null)
        {
            // Odjava pre Dispose: zatvaranje izlaza javlja PlaybackStopped, a to nije kraj pesme.
            output.PlaybackStopped -= OnOutputStopped;
            output.Dispose();
        }

        reader?.Dispose();
    }

    private WaveStream? CurrentReader()
    {
        lock (_gate)
        {
            return _reader;
        }
    }

    private void SetState(SingleFilePlayerState state)
    {
        lock (_gate)
        {
            _state = state;
        }

        OnStateChanged();
    }

    private void OnStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_isDisposed, this);
}
