using System.Diagnostics;
using VukinamP.WinampVis;

namespace VukinamP.VisHost;

/// <summary>
/// Pokreće dodatak na svojoj niti (kao Winamp vizualizaciona nit): Init, pa Render na svakih delayMs uz poruke
/// prozora, sa zvukom iz deljene memorije. Gasi ga kad VukinamP to zatraži, kad se VukinamP ugasi, kad korisnik zatvori
/// prozor ili kad dodatak sam zatraži.
/// </summary>
internal sealed class VisRunner : IDisposable
{
    private const int MinDelayMilliseconds = 10;
    private const int MaxDelayMilliseconds = 40;

    private readonly HostOptions _options;
    private readonly string _winampDirectory;
    private readonly VisFrame _frame = new();
    private VisSharedMemory? _memory;
    private WinampHostWindow? _host;
    private VisPlugin? _plugin;
    private Process? _parent;
    private System.Windows.Forms.Timer? _timer;
    private int _lastSequence = -1;
    private bool _isStopping;

    public VisRunner(HostOptions options)
    {
        _options = options;
        _winampDirectory = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(options.PluginPath))) ?? string.Empty;
    }

    /// <summary>Izlazni kod: 0 uspeh, 2 dodatak nije učitan, 3 Init nije uspeo.</summary>
    public int ExitCode { get; private set; }

    /// <summary>Radi do gašenja dodatka (na niti koja je pozove, sa petljom poruka).</summary>
    public void Run()
    {
        if (_options.MemoryName.Length > 0)
        {
            _memory = VisSharedMemory.Open(_options.MemoryName);
            if (_memory is null)
            {
                HostLog.Write($"Deljena memorija '{_options.MemoryName}' ne postoji.");
            }
        }

        _parent = TryGetParent(_options.ParentProcessId);
        _host = new WinampHostWindow(_winampDirectory, _options.SettingsDirectory, _memory, _frame);
        _host.FrameClosed += (_, _) => Stop("korisnik je zatvorio prozor");

        try
        {
            _plugin = VisPlugin.Load(_options.PluginPath, _options.ModuleIndex, _host.Handle);
        }
        catch (Exception exception) when (exception is InvalidOperationException or DllNotFoundException or BadImageFormatException)
        {
            HostLog.Write("Dodatak nije učitan: " + exception.Message);
            ExitCode = 2;
            return;
        }

        HostLog.Write($"Dodatak '{_plugin.Description}' ({_options.PluginPath}).");

        if (_options.Configure)
        {
            _plugin.Configure();
            return;
        }

        ReadFrame();
        var result = _plugin.Init();
        if (result != 0)
        {
            HostLog.Write($"Init dodatka nije uspeo ({result}).");
            ExitCode = 3;
            return;
        }

        _timer = new System.Windows.Forms.Timer
        {
            Interval = Math.Clamp(_plugin.DelayMilliseconds, MinDelayMilliseconds, MaxDelayMilliseconds),
        };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Application.Run();

        HostLog.Write("Kraj.");
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _host?.Dispose();
        _memory?.Dispose();
        _parent?.Dispose();
    }

    private static Process? TryGetParent(int processId)
    {
        if (processId <= 0)
        {
            return null;
        }

        try
        {
            return Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void Tick()
    {
        if (_isStopping || _plugin is null)
        {
            return;
        }

        if (_memory?.IsQuitRequested == true)
        {
            Stop("VukinamP je zatražio gašenje");
            return;
        }

        if (_parent is not null && _parent.HasExited)
        {
            Stop("VukinamP se ugasio");
            return;
        }

        ReadFrame();
        if (!_plugin.Render(_frame))
        {
            Stop("dodatak je zatražio gašenje");
        }
    }

    private void ReadFrame()
    {
        if (_memory is null || _memory.Sequence == _lastSequence)
        {
            return;
        }

        _lastSequence = _memory.Sequence;
        _memory.Read(_frame);
        _host?.UpdateTitle();
    }

    private void Stop(string reason)
    {
        if (_isStopping)
        {
            return;
        }

        _isStopping = true;
        _timer?.Stop();
        HostLog.Write("Gašenje: " + reason + ".");
        _host?.BeginQuit();
        _plugin?.Quit();
        Application.ExitThread();
    }
}
