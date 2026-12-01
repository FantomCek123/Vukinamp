using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using VukinamP.Audio.Decoding;
using VukinamP.Audio.Engine;
using VukinamP.Audio.Loudness;
using VukinamP.Audio.Settings;
using VukinamP.Core.Settings;
using VukinamP.Ffmpeg;
using VukinamP.Infrastructure.Logging;
using VukinamP.Infrastructure.Loudness;
using VukinamP.Infrastructure.Paths;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Infrastructure.Session;
using VukinamP.Infrastructure.Settings;
using VukinamP.Playback.Ordering;
using VukinamP.Playback.Picking;
using VukinamP.Playback.Player;
using VukinamP.Playback.Selection;
using VukinamP.Playback.Session;
using VukinamP.Playback.Settings;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Everything;
using VukinamP.Sources.Importing;
using VukinamP.Sources.Metadata;
using VukinamP.Sources.Processes;
using VukinamP.Sources.Resolving;
using VukinamP.Sources.Settings;
using VukinamP.Sources.Subtitles;
using VukinamP.Sources.Tools;
using VukinamP.Sources.YouTube;
using VukinamP.Sources.YtDlp;
using VukinamP.UI.Diagnostics;
using VukinamP.UI.Errors;
using VukinamP.UI.Instances;
using VukinamP.UI.MediaControls;
using VukinamP.UI.Power;
using VukinamP.UI.Settings;
using VukinamP.UI.Shell;
using VukinamP.UI.Skins;
using VukinamP.UI.Taskbar;
using VukinamP.UI.VideoWindow;
using VukinamP.Video.Decoding;
using VukinamP.Video.Settings;

namespace VukinamP.UI;

/// <summary>Composition root: ovde se sve povezuje. Ostatak UI-ja vidi samo <see cref="IPlayer"/>.</summary>
internal static partial class Program
{
    /// <summary>Ime plejliste koja se pravi kad sesija nema nijednu (prvo pokretanje).</summary>
    private const string DefaultPlaylistName = "Playlist";

    private const int StartupFailedExitCode = 1;

    /// <summary>Koliko se najviše čeka upis sesije kad se Windows gasi ili se korisnik odjavljuje.</summary>
    private static readonly TimeSpan SessionEndingSaveTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Koliko se najviše čeka da log stigne na disk pre "Save log…".</summary>
    private static readonly TimeSpan LogFlushTimeout = TimeSpan.FromSeconds(2);

    private const string UnresponsiveInstanceText =
        "VukinamP is already running but is not responding. Wait a moment and try again, or close it in Task Manager.";

    [STAThread]
    private static void Main(string[] args)
    {
        // Deinstaler: samo briše "Open with" upise ovog korisnika i izlazi (bez prozora, loga i podešavanja).
        if (InstallerIntegration.IsUnregister(args))
        {
            FileAssociations.ForCurrentProcess(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance).Apply(isEnabled: false);
            return;
        }

        ApplicationConfiguration.Initialize();
        var paths = AppPaths.ForCurrentProcess();

        // Samo jedna instanca nad istim podacima. Provera je pre loga i učitavanja: drugo pokretanje ("Open with",
        // dvoklik na fajl) samo preda putanje prvom, koje izdiže svoj prozor, i odmah izađe.
        var sources = CommandLineSources.Normalize(args, Environment.CurrentDirectory);
        var instanceKey = InstanceKey.ForCurrentUser(paths.RootDirectory);
        using var instance = InstanceStartup.Start(instanceKey, sources, InstanceStartup.DefaultTimeout);
        if (instance.Role != InstanceRole.Primary)
        {
            if (instance.Role == InstanceRole.Unresponsive)
            {
                UserMessages.ShowError(owner: null, UnresponsiveInstanceText);
                Environment.ExitCode = StartupFailedExitCode;
            }

            return;
        }

        // Instaler po ovom mutexu vidi da VukinamP radi i traži da se zatvori pre nadogradnje ili deinstalacije.
        using var runningMutex = new Mutex(initiallyOwned: false, InstallerIntegration.RunningMutexName);

        // Log prvi, da i greške pri pokretanju (podešavanja, sesija, zvuk) imaju gde da se upišu.
        using var logging = new FileLoggerFactory(new FileLoggerOptions(paths.LogsDirectory)
        {
            MinimumLevel = FileLoggerOptions.ParseLevel(Environment.GetEnvironmentVariable(FileLoggerOptions.LevelEnvironmentVariable)),
        });
        var logger = logging.CreateLogger(typeof(Program).FullName!);
        UserMessages.LogsDirectory = paths.LogsDirectory;

        var errors = new UnhandledErrorHandler(logging.CreateLogger<UnhandledErrorHandler>(), logging.Close, paths.LogsDirectory);
        errors.Install();
        LogStartup(logger, paths, logging.MinimumLevel);

        // Kanal za druga pokretanja kreće odmah, da ne čekaju dok se sesija učitava; zahtevi čekaju glavni prozor.
        // Izvori sa komandne linije ove instance idu istim putem, pa se spajaju sa onima koji stignu odmah posle.
        using var instanceServer = new InstanceMessageServer(instanceKey.PipeName, logging.CreateLogger<InstanceMessageServer>());
        instanceServer.Start();
        if (sources.Count > 0)
        {
            instanceServer.Enqueue(sources);
        }

        var isRunning = false;
        try
        {
            Run(paths, logging, logger, errors, instanceServer, hasStartupSources: sources.Count > 0, () => isRunning = true);
            LogStopped(logger);
        }
#pragma warning disable CA1031 // Poslednja odbrana: svaka greška ide u log i u poruku korisniku.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            errors.ReportFatal(exception, isStartup: !isRunning);
            Environment.ExitCode = StartupFailedExitCode;
        }
        finally
        {
            errors.Uninstall();
        }
    }

    private static void Run(
        AppPaths paths,
        FileLoggerFactory logging,
        ILogger logger,
        UnhandledErrorHandler errors,
        InstanceMessageServer instanceServer,
        bool hasStartupSources,
        Action onRunning)
    {
        var catalog = new SettingsCatalog(
            [.. PlaybackSettings.All, .. AudioSettings.All, .. YouTubeSettings.All, .. SearchSettings.All, .. VideoSettings.All, .. UiSettings.All]);
        var settings = new SettingsService(
            catalog,
            new JsonSettingsStore(paths.SettingsFile, catalog, logging.CreateLogger<JsonSettingsStore>()),
            logger: logging.CreateLogger<SettingsService>());
        // Spoljni alati (yt-dlp i Deno za YouTube, FFmpeg za fajlove koje Windows ne ume) se preuzimaju u folder alata
        // tek kad zatrebaju.
        var processRunner = new ProcessRunner();
        using var toolDownloader = new HttpFileDownloader();
        using var tools = new ExternalToolManager(paths.ToolsDirectory, processRunner, toolDownloader, logging.CreateLogger<ExternalToolManager>());

        // Zvuk i slika: Media Foundation (Windows), a za formate i kodeke koje on ne ume (MKV sa E-AC3/AC3/DTS, Opus,
        // Ogg, APE, WebM...) FFmpeg. Merenje glasnoće otvara fajlove isto kao puštanje.
        var ffmpeg = new FfmpegMedia(new FfmpegToolLocator(tools), logging.CreateLogger<FfmpegMedia>());
        var audioFiles = new LocalAudioFileOpener(ffmpeg, logging.CreateLogger<LocalAudioFileOpener>());

        var loudness = new LoudnessService(
            new LoudnessAnalyzer(audioFiles),
            paths.LoudnessCacheFile,
            logger: logging.CreateLogger<LoudnessService>());
        using var sessionState = new JsonSessionStore(
            paths.SessionFile,
            SessionLocationCodecs.CreateDefault(),
            logging.CreateLogger<JsonSessionStore>());
        using var sessionStore = new SessionSnapshotStore(
            sessionState,
            new SessionPlaylistStore(paths.PlaylistsDirectory, M3uLocationCodecs.CreateDefault(), logging.CreateLogger<SessionPlaylistStore>()),
            logging.CreateLogger<SessionSnapshotStore>());

        // Pre UI konteksta: čekanje na UI niti bez petlje poruka bi inače moglo da se zaglavi.
        var sessionLoad = sessionStore.LoadAsync();
        Task.WaitAll(settings.LoadAsync(), loudness.LoadAsync(), sessionLoad);

        // Prioritet procesa (podešavanje "Other"); menja se i dok program radi.
        ApplyProcessPriority(logger, settings.GetValue(ProcessPrioritySetting.Instance));

        var uiContext = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(uiContext);

        // Izabrani izlazni uređaj (dok nije dostupan, podrazumevani); po njemu se bira i frekvencija miksera.
        var engine = new AudioEngine(
            new AudioEngineOptions { OutputDeviceId = settings.GetOutputDeviceId(), FileOpener = audioFiles },
            logging);
        var selector = new NextTrackSelector(
            new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance));

        // YouTube: pesme se skidaju u keš na disku.
        using var ytDlp = new YtDlpRunner(tools, processRunner, logger: logging.CreateLogger<YtDlpRunner>());
        var youTubeCache = new YouTubeAudioCache(paths.CacheDirectory);
        using var youTube = new YouTubeMediaResolver(
            ytDlp,
            youTubeCache,
            settings.GetYouTubeCacheLimit,
            logger: logging.CreateLogger<YouTubeMediaResolver>());
        youTube.TrimCacheInBackground();

        var resolver = new MediaResolverChain([LocalFileMediaResolver.Instance, youTube]);

        // Plejer nastavlja tamo gde je stao: plejliste, queue, istorija, ciklusi, tranzicija, Shuffle i Repeat.
        var startup = PlayerStartup.FromSession(sessionLoad.Result.Snapshot, DefaultPlaylistName);
        if (!settings.GetResumePositionOnStartup())
        {
            startup = startup.WithoutResumePosition();
        }
        var player = new PlayerController(
            engine,
            resolver,
            selector,
            settings,
            TimeProvider.System,
            startup,
            uiContext,
            logging.CreateLogger<PlayerController>(),
            loudness);

        // Periodično čuvanje (pad programa ne briše sesiju); interval je podešavanje i menja se odmah.
        // Raspored prozora zna samo UI, pa se dodaje snimku kontrolera.
        MainForm? mainForm = null;
        SessionSnapshot TakeSnapshot() =>
            player.GetSessionSnapshot().WithWindows(mainForm?.WindowLayout ?? startup.Session.Windows);

        // "Open with" za audio fajlove (podešavanje); pri pokretanju se ispravlja putanja ako je program premešten.
        var associations = FileAssociations.ForCurrentProcess(logging.CreateLogger<FileAssociations>());
        associations.OnStartup(settings.GetValue(FileAssociationSetting.Instance));

        var saver = new PeriodicSessionSaver(
            sessionStore,
            TakeSnapshot,
            TimeProvider.System,
            settings.GetSessionSaveOptions(),
            logger: logging.CreateLogger<PeriodicSessionSaver>());
        void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)
        {
            if (e.Affects(SessionSaveIntervalSetting.Instance))
            {
                saver.UpdateOptions(settings.GetSessionSaveOptions());
            }

            if (e.Affects(YouTubeCacheSizeSetting.Instance))
            {
                youTube.TrimCacheInBackground();
            }

            if (e.Affects(OutputDeviceSetting.Instance))
            {
                engine.OutputDeviceId = settings.GetOutputDeviceId();
            }

            if (e.Affects(FileAssociationSetting.Instance))
            {
                associations.Apply(settings.GetValue(FileAssociationSetting.Instance));
            }

            if (e.Affects(ProcessPrioritySetting.Instance))
            {
                ApplyProcessPriority(logger, settings.GetValue(ProcessPrioritySetting.Instance));
            }
        }

        void OnSignInRequired(object? sender, EventArgs e) => mainForm?.ShowSignInRequired();

        // Preuzimanje alata (npr. FFmpeg pri prvom MKV-u) zadrži pesmu nekoliko sekundi; natpis kaže zašto.
        void OnToolDownloadStarted(object? sender, ExternalToolEventArgs e) => mainForm?.ShowNoticeFromAnyThread(ToolNoticeText.FormatDownloading(e.ToolName));

        void OnToolPreparationFailed(object? sender, ExternalToolEventArgs e) => mainForm?.ShowNoticeFromAnyThread(ToolNoticeText.FormatFailed(e.ToolName));

        void OnSessionEnding(object? sender, SessionEndingEventArgs e) => SaveSession(saver, SessionEndingSaveTimeout);

        settings.Changed += OnSettingsChanged;
        youTube.SignInRequired += OnSignInRequired;
        tools.DownloadStarted += OnToolDownloadStarted;
        tools.PreparationFailed += OnToolPreparationFailed;
        SystemEvents.SessionEnding += OnSessionEnding;
        saver.Start();

        // Pad sa druge niti: pre gašenja se pokušava upis sesije.
        errors.SaveSession = timeout => SaveSession(saver, timeout);

        // Metapodaci dodatih pesama (naslov, izvođač, trajanje) stižu u pozadini i idu plejeru kao izmena pesama.
        // Pri pokretanju se čitaju samo pesme koje ih još nemaju (ostale ih nose iz M3U plejlisti programa).
        var metadata = new TrackMetadataLoader(TagLibMetadataReader.Instance, player.UpdateTracks, logging.CreateLogger<TrackMetadataLoader>());
        metadata.EnqueueMissing(startup.GetKnownTracks());

        // Izvori pesama: lokalne putanje i YouTube linkovi (video ili plejlista).
        var importer = new TrackImporterChain(
        [
            LocalPathTrackImporter.Instance,
            new YouTubeTrackImporter(ytDlp, settings.GetYouTubePlaylistLinkMode, youTubeCache, logging.CreateLogger<YouTubeTrackImporter>()),
        ]);

        // Pretraga fajlova (prozor "Search", taster L): Everything kad radi, inače sopstveni indeks diskova, koji postoji
        // samo dok je prozor otvoren (i malo posle) i čuva se u fajl za sledeće otvaranje.
        var everything = new EverythingClient();
        var localSearch = new LocalFileSearch(
            new LocalFileSearchOptions { IndexFile = paths.SearchIndexFile },
            TimeProvider.System,
            logging.CreateLogger<LocalFileSearch>());
        var fileSearch = new FileSearchService(everything, localSearch, settings.GetUseEverything, TimeProvider.System, logging.CreateLogger<FileSearchService>());

        // "Save log…" i "Open log folder": log se spusti na disk pre pakovanja, da u ZIP uđu i poslednji redovi.
        var logActions = new LogActions(paths, GetVersion(), () => logging.Flush(LogFlushTimeout), logging.CreateLogger<LogActions>());

        // Font teksta oba prozora je podešavanje ("Window font"); glavni prozor ga menja i dok program radi.
        using var skin = new DefaultSkin(InstalledFonts.Resolve(settings.GetValue(WindowFontSetting.Instance)));
        try
        {
            // Slika iz video fajlova (Media Foundation, hardversko dekodovanje gde postoji, a kad Windows ne ume, FFmpeg);
            // zvuk ostaje sat.
            // Titlovi i tekstovi pesama sa interneta (OpenSubtitles.org, bsplayer-subtitles.com, lrclib.net), samo na zahtev.
            using var onlineSubtitles = SubtitleSearchService.CreateDefault(logging.CreateLogger<SubtitleSearchService>());
            var video = new VideoServices(
                new FallbackVideoSourceFactory(
                    new MediaFoundationVideoSourceFactory(logging.CreateLogger<MediaFoundationVideoSource>()),
                    ffmpeg,
                    logging.CreateLogger<FallbackVideoSourceFactory>()),
                logging,
                onlineSubtitles,
                paths.SubtitlesDirectory);
            mainForm = new MainForm(
                player,
                settings,
                skin,
                importer,
                metadata,
                startup.Session.Windows,
                youTube,
                youTube,
                fileSearch,
                logActions,
                video,
                Path.Combine(paths.RootDirectory, "Visualization"),
                logging.CreateLogger<VukinamP.UI.WinampVisualization.WinampVisController>(),
                new VukinamP.UI.Saving.SavableFileLocator(youTubeCache.GetPath),
                logging.CreateLogger<VukinamP.UI.Saving.PlayingFileSaver>());
            using (mainForm)
            {
                // Windows medijske kontrole: medijski tasteri i slušalice rade i kad prozor nije u fokusu, a naslov se
                // vidi u prikazu Windowsa. Vezane su za glavni prozor, pa mu se ručka pravi ovde.
                using var mediaDisplay = SystemMediaControlsDisplay.TryCreate(mainForm.Handle, logging.CreateLogger<SystemMediaControlsDisplay>());
                using var mediaControls = mediaDisplay is null ? null : new MediaControlsBridge(player, mediaDisplay);

                // Prev, Play/Pause i Next u pregledu prozora na traci zadataka (dodaju se kad Windows napravi dugme).
                using var taskbarButtons = new TaskbarThumbButtons(mainForm.Handle, logging.CreateLogger<TaskbarThumbButtons>());
                mainForm.AttachTaskbarButtons(taskbarButtons);

                // Računar ne ide u spavanje dok muzika svira (podešavanje); zahtev važi za UI nit.
                using var sleepPrevention = new SleepPrevention(player, settings, WindowsExecutionState.Instance);

                // Fajlovi sa komandne linije i iz drugih pokretanja stižu na UI nit, kad petlja poruka krene.
                var form = mainForm;
                instanceServer.SetHandler(form.OpenSources, uiContext);

                // "When VukinamP starts: Start playing": poslednja pesma kreće kad petlja poruka počne. Pokretanje sa
                // fajlovima ih ionako pušta, pa se tada ne dira.
                if (!hasStartupSources && settings.GetValue(StartupActionSetting.Instance) == StartupAction.Play)
                {
                    LogStartupPlay(logger);
                    player.Play();
                }

                onRunning();
                Application.Run(mainForm);
                LogMainWindowClosed(logger);
            }
        }
        finally
        {
            // Gašenje bez UI konteksta: petlja poruka je završena, a nastavci ne smeju da čekaju na nju.
            // Svaki korak ide sam: greška jednog ide u log i ne preskače ostale (npr. poslednji upis sesije).
            SynchronizationContext.SetSynchronizationContext(null);

            // Prvo prestaje prijem: novo pokretanje tada čeka da se ova instanca zatvori i postaje prva.
            ShutdownStep(logger, nameof(instanceServer), instanceServer.Dispose);
            errors.SaveSession = null;
            SystemEvents.SessionEnding -= OnSessionEnding;
            youTube.SignInRequired -= OnSignInRequired;
            tools.DownloadStarted -= OnToolDownloadStarted;
            tools.PreparationFailed -= OnToolPreparationFailed;
            settings.Changed -= OnSettingsChanged;
            ShutdownStep(logger, nameof(localSearch), localSearch.Dispose);
            ShutdownStep(logger, nameof(everything), everything.Dispose);
            ShutdownStep(logger, nameof(metadata), () => metadata.DisposeAsync().AsTask().GetAwaiter().GetResult());
            ShutdownStep(logger, nameof(player), () => player.DisposeAsync().AsTask().GetAwaiter().GetResult());

            // Poslednji upis posle zaustavljanja kontrolera (stanje se više ne menja), dok je pesma još u engine-u (pozicija).
            ShutdownStep(logger, nameof(saver), () => saver.DisposeAsync().AsTask().GetAwaiter().GetResult());
            ShutdownStep(logger, nameof(loudness), () => loudness.DisposeAsync().AsTask().GetAwaiter().GetResult());
            ShutdownStep(logger, nameof(engine), engine.Dispose);
            ShutdownStep(logger, nameof(settings), () => settings.DisposeAsync().AsTask().GetAwaiter().GetResult());
        }
    }

    // Windows posle odgovora na obaveštenje o gašenju može da ugasi program bez izlaska iz petlje poruka; isto važi
    // za pad sa druge niti. Vraća da li je upis završen na vreme.
    private static bool SaveSession(PeriodicSessionSaver saver, TimeSpan timeout)
    {
        try
        {
            return saver.SaveNowAsync().Wait(timeout);
        }
        catch (AggregateException)
        {
            // Neuspeo upis ne sme da zadrži gašenje; ostaje poslednji periodični upis (greška je već u logu).
            return false;
        }
        catch (ObjectDisposedException)
        {
            // Program se već gasi i poslednji upis je u toku.
            return false;
        }
    }

    // Windows može da odbije (npr. politika sistema); program tada radi sa običnim prioritetom.
    private static void ApplyProcessPriority(ILogger logger, ProcessPriorityClass priority)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            if (process.PriorityClass != priority)
            {
                process.PriorityClass = priority;
                LogProcessPriority(logger, priority);
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            LogProcessPriorityFailed(logger, priority, exception);
        }
    }

    private static void ShutdownStep(ILogger logger, string name, Action step)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            step();
            var milliseconds = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            LogShutdownStepDone(logger, name, milliseconds);
        }
#pragma warning disable CA1031 // Gašenje mora da stigne do kraja; greška ide u log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogShutdownStepFailed(logger, name, exception);
        }
    }

    // Prvi red svakog pokretanja u logu: verzija, sistem i gde su podaci (za dijagnostiku tuđih problema).
    private static void LogStartup(ILogger logger, AppPaths paths, LogLevel minimumLevel)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        var version = GetVersion();
        var operatingSystem = Environment.OSVersion.VersionString;
        var framework = RuntimeInformation.FrameworkDescription;
        var architecture = RuntimeInformation.ProcessArchitecture;
        var isPortable = paths.IsPortable;
        var dataDirectory = paths.RootDirectory;
        LogStarted(logger, version, operatingSystem, framework, architecture, isPortable, dataDirectory, minimumLevel);
    }

    private static string GetVersion()
    {
        var assembly = typeof(Program).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? string.Empty;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "VukinamP {Version} pokrenut: {OperatingSystem}, {Framework}, {Architecture}, prenosivi režim {IsPortable}, podaci u {DataDirectory}, nivo loga {MinimumLevel}.")]
    private static partial void LogStarted(
        ILogger logger,
        string version,
        string operatingSystem,
        string framework,
        Architecture architecture,
        bool isPortable,
        string dataDirectory,
        LogLevel minimumLevel);

    [LoggerMessage(Level = LogLevel.Information, Message = "VukinamP zatvoren.")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Glavni prozor je zatvoren; program se gasi.")]
    private static partial void LogMainWindowClosed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Korak gašenja {Step}: {Milliseconds} ms.")]
    private static partial void LogShutdownStepDone(ILogger logger, string step, long milliseconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Prioritet procesa: {Priority}.")]
    private static partial void LogProcessPriority(ILogger logger, ProcessPriorityClass priority);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Prioritet procesa {Priority} nije postavljen.")]
    private static partial void LogProcessPriorityFailed(ILogger logger, ProcessPriorityClass priority, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Podešavanje pokretanja: poslednja pesma kreće odmah.")]
    private static partial void LogStartupPlay(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Korak gašenja {Step} nije uspeo.")]
    private static partial void LogShutdownStepFailed(ILogger logger, string step, Exception exception);
}
