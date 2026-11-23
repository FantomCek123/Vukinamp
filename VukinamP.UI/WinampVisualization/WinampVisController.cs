using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.Settings;
using VukinamP.WinampVis;

namespace VukinamP.UI.WinampVisualization;

/// <summary>
/// Winamp vizualizacije u VukinamP-u (zahtev korisnika: "uzmi od Winampa isto takvo"): pokreće izabrani dodatak iz
/// instaliranog Winampa (MilkDrop 2, AVS, G-Force...) u 32-bitnom pomoćnom programu VukinamP.VisHost i šalje mu zvuk,
/// naziv pesme i stanje kroz deljenu memoriju, oko 50 puta u sekundi. Komande plejera koje dodatak pošalje (npr.
/// MilkDrop tasteri z, x, c, v, b) izvršava VukinamP.
/// </summary>
public sealed partial class WinampVisController : IDisposable
{
    public const string HostFolder = "VisHost";

    public const string HostExecutable = "VukinamP.VisHost.exe";

    private static readonly TimeSpan FeedInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(4);

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly string _settingsDirectory;
    private readonly Action<int> _executeCommand;
    private readonly SynchronizationContext? _ui;
    private readonly ILogger _logger;
    private readonly string _hostPath;
    private readonly VisFrame _frame = new();
    private readonly float[] _waveform = new float[VisFrame.Samples];
    private readonly float[] _spectrum = new float[VisFrame.Samples];
    private readonly Lock _gate = new();
    private Process? _process;
    private VisSharedMemory? _memory;
    private System.Threading.Timer? _feedTimer;
    private string? _winampDirectory;
    private bool _isWinampSearched;

    /// <param name="player">Izvor zvuka (talas, spektar), naziva pesme i stanja.</param>
    /// <param name="settings">Izabrani dodatak (<see cref="VisualizationPluginSetting"/>).</param>
    /// <param name="settingsDirectory">Folder za podešavanja dodataka (njihov "Winamp ini" folder).</param>
    /// <param name="executeCommand">Izvršava Winamp komandu plejera (<see cref="WinampCommands"/>) na UI niti.</param>
    public WinampVisController(
        IPlayer player,
        ISettings settings,
        string settingsDirectory,
        Action<int> executeCommand,
        ILogger<WinampVisController>? logger = null,
        string? hostPath = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsDirectory);
        ArgumentNullException.ThrowIfNull(executeCommand);

        _player = player;
        _settings = settings;
        _settingsDirectory = settingsDirectory;
        _executeCommand = executeCommand;
        _ui = SynchronizationContext.Current;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _hostPath = hostPath ?? Path.Combine(AppContext.BaseDirectory, HostFolder, HostExecutable);
    }

    /// <summary>Dodatak je pokrenut ili ugašen (na UI niti).</summary>
    public event EventHandler? RunningChanged;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _process is { HasExited: false };
            }
        }
    }

    /// <summary>Folder instaliranog Winampa; null kad ga nema.</summary>
    public string? WinampDirectory
    {
        get
        {
            if (!_isWinampSearched)
            {
                _winampDirectory = WinampVisPlugins.FindWinampDirectory();
                _isWinampSearched = true;
            }

            return _winampDirectory;
        }
    }

    /// <summary>Dodaci iz instaliranog Winampa (prazno kad Winamp nije instaliran).</summary>
    public IReadOnlyList<WinampVisPlugin> Plugins => WinampVisPlugins.Find(WinampDirectory);

    /// <summary>Izabrani dodatak, ako postoji na računaru.</summary>
    public WinampVisPlugin? SelectedPlugin
    {
        get
        {
            var selected = _settings.GetValue(VisualizationPluginSetting.Instance);
            var plugins = Plugins;
            return plugins.FirstOrDefault(plugin => string.Equals(plugin.FileName, selected, StringComparison.OrdinalIgnoreCase))
                ?? plugins.FirstOrDefault(plugin => string.Equals(plugin.FileName, WinampVisPlugins.DefaultFileName, StringComparison.OrdinalIgnoreCase))
                ?? (plugins.Count > 0 ? plugins[0] : null);
        }
    }

    /// <summary>Pokreće izabrani dodatak (ako već radi, ne radi ništa).</summary>
    public WinampVisStartResult Start()
    {
        if (IsRunning)
        {
            return WinampVisStartResult.Started;
        }

        var check = Check(out var plugin);
        if (check != WinampVisStartResult.Started || plugin is null)
        {
            return check;
        }

        var memory = VisSharedMemory.Create(VisSharedMemory.GetName(Environment.ProcessId));
        memory.RequestQuit(false);
        Feed(memory);

        var process = StartHost(plugin, configure: false, memory.Name);
        if (process is null)
        {
            memory.Dispose();
            return WinampVisStartResult.HostFailed;
        }

        lock (_gate)
        {
            _memory = memory;
            _process = process;
            _feedTimer = new System.Threading.Timer(_ => FeedTick(), null, FeedInterval, FeedInterval);
        }

        LogStarted(_logger, plugin.FileName);
        RaiseRunningChanged();
        return WinampVisStartResult.Started;
    }

    /// <summary>Traži od dodatka da se ugasi (ugasi ga sam za nekoliko sekundi ako ne posluša).</summary>
    public void Stop()
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            _memory?.RequestQuit();
        }

        if (process is null || process.HasExited)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            using var timeout = new CancellationTokenSource(StopTimeout);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                LogKilled(_logger);
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // Već se ugasio.
                }
            }
        });
    }

    public void Toggle()
    {
        if (IsRunning)
        {
            Stop();
        }
        else
        {
            Start();
        }
    }

    /// <summary>Prozor podešavanja izabranog dodatka (Winamp: Configure plug-in); dok radi, prvo se ugasi.</summary>
    public WinampVisStartResult Configure()
    {
        var check = Check(out var plugin);
        if (check != WinampVisStartResult.Started || plugin is null)
        {
            return check;
        }

        if (IsRunning)
        {
            Stop();
        }

        using var process = StartHost(plugin, configure: true, memoryName: null);
        return process is null ? WinampVisStartResult.HostFailed : WinampVisStartResult.Started;
    }

    public void Dispose()
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            _memory?.RequestQuit();
            _feedTimer?.Dispose();
            _feedTimer = null;
        }

        // Pri izlazu se dodatak gasi sam (vidi da je VukinamP ugašen); kratko se sačeka da uredno sačuva podešavanja.
        if (process is { HasExited: false } && !process.WaitForExit(StopTimeout))
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException)
            {
                // Već se ugasio.
            }
        }

        lock (_gate)
        {
            _process?.Dispose();
            _process = null;
            _memory?.Dispose();
            _memory = null;
        }
    }

    private WinampVisStartResult Check(out WinampVisPlugin? plugin)
    {
        plugin = null;
        if (WinampDirectory is null)
        {
            return WinampVisStartResult.WinampNotFound;
        }

        plugin = SelectedPlugin;
        if (plugin is null)
        {
            return WinampVisStartResult.NoPlugins;
        }

        return File.Exists(_hostPath) ? WinampVisStartResult.Started : WinampVisStartResult.HostFailed;
    }

    private Process? StartHost(WinampVisPlugin plugin, bool configure, string? memoryName)
    {
        Directory.CreateDirectory(_settingsDirectory);
        var start = new ProcessStartInfo(_hostPath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(plugin.FilePath) ?? _settingsDirectory,
        };
        start.ArgumentList.Add("--plugin");
        start.ArgumentList.Add(plugin.FilePath);
        start.ArgumentList.Add("--settings");
        start.ArgumentList.Add(_settingsDirectory);
        start.ArgumentList.Add("--parent");
        start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (memoryName is not null)
        {
            start.ArgumentList.Add("--memory");
            start.ArgumentList.Add(memoryName);
        }

        if (configure)
        {
            start.ArgumentList.Add("--config");
        }

        try
        {
            var process = Process.Start(start);
            if (process is not null && !configure)
            {
                process.EnableRaisingEvents = true;
                process.Exited += (_, _) => OnHostExited(process);
            }

            return process;
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            LogStartFailed(_logger, exception, _hostPath);
            return null;
        }
    }

    private void OnHostExited(Process process)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(process, _process))
            {
                return;
            }

            LogExited(_logger, process.ExitCode);
            _feedTimer?.Dispose();
            _feedTimer = null;
            _memory?.Dispose();
            _memory = null;
            _process = null;
        }

        process.Dispose();
        RaiseRunningChanged();
    }

    private void FeedTick()
    {
        VisSharedMemory? memory;
        lock (_gate)
        {
            memory = _memory;
        }

        if (memory is null)
        {
            return;
        }

        try
        {
            Feed(memory);
            var command = memory.TakeCommand();
            if (WinampCommands.IsPlayerCommand(command))
            {
                Post(() => _executeCommand(command));
            }
        }
        catch (ObjectDisposedException)
        {
            // Dodatak se upravo ugasio.
        }
    }

    // Zvuk koji se čuje (talas i spektar), stanje, položaj i naziv pesme.
    private void Feed(VisSharedMemory memory)
    {
        _player.ReadWaveform(_waveform);
        _player.ReadSpectrum(_spectrum);
        _frame.SetAudio(_waveform, _spectrum);

        var snapshot = _player.Snapshot;
        _frame.PlayState = snapshot.Status switch
        {
            PlayerStatus.Playing => 1,
            PlayerStatus.Paused => 3,
            _ => 0,
        };
        _frame.PositionMilliseconds = (int)Math.Min(int.MaxValue, snapshot.Position.TotalMilliseconds);
        _frame.LengthMilliseconds = (int)Math.Min(int.MaxValue, snapshot.Duration?.TotalMilliseconds ?? 0);
        _frame.Title = snapshot.Track is { } track ? TrackRowText.GetName(track) : string.Empty;
        memory.Write(_frame);
    }

    private void RaiseRunningChanged() => Post(() => RunningChanged?.Invoke(this, EventArgs.Empty));

    private void Post(Action action)
    {
        if (_ui is null)
        {
            action();
        }
        else
        {
            _ui.Post(_ => action(), null);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Winamp vizualizacija pokrenuta: {Plugin}.")]
    private static partial void LogStarted(ILogger logger, string plugin);

    [LoggerMessage(Level = LogLevel.Information, Message = "Winamp vizualizacija ugašena (izlazni kod {ExitCode}).")]
    private static partial void LogExited(ILogger logger, int exitCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Winamp vizualizacija se nije ugasila na vreme; prekinuta je.")]
    private static partial void LogKilled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Pomoćni program za Winamp vizualizacije ne može da se pokrene ({Path}).")]
    private static partial void LogStartFailed(ILogger logger, Exception exception, string path);
}
