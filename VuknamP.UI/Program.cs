using Microsoft.Win32;
using VuknamP.Audio.Engine;
using VuknamP.Audio.Loudness;
using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Loudness;
using VuknamP.Infrastructure.Paths;
using VuknamP.Infrastructure.Playlists.M3u;
using VuknamP.Infrastructure.Session;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Player;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Sources.Importing;
using VuknamP.Sources.Metadata;
using VuknamP.Sources.Processes;
using VuknamP.Sources.Resolving;
using VuknamP.Sources.Settings;
using VuknamP.Sources.Tools;
using VuknamP.Sources.YouTube;
using VuknamP.Sources.YtDlp;
using VuknamP.UI.Settings;
using VuknamP.UI.Skins;

namespace VuknamP.UI;

/// <summary>Composition root: ovde se sve povezuje. Ostatak UI-ja vidi samo <see cref="IPlayer"/>.</summary>
internal static class Program
{
    /// <summary>Ime plejliste koja se pravi kad sesija nema nijednu (prvo pokretanje).</summary>
    private const string DefaultPlaylistName = "Playlist";

    /// <summary>Koliko se najviše čeka upis sesije kad se Windows gasi ili se korisnik odjavljuje.</summary>
    private static readonly TimeSpan SessionEndingSaveTimeout = TimeSpan.FromSeconds(3);

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var paths = AppPaths.ForCurrentProcess();
        var catalog = new SettingsCatalog([.. PlaybackSettings.All, .. YouTubeSettings.All, .. UiSettings.All]);
        var settings = new SettingsService(catalog, new JsonSettingsStore(paths.SettingsFile, catalog));
        var loudness = new LoudnessService(LoudnessAnalyzer.Instance, paths.LoudnessCacheFile);
        using var sessionState = new JsonSessionStore(paths.SessionFile, SessionLocationCodecs.CreateDefault());
        using var sessionStore = new SessionSnapshotStore(
            sessionState,
            new SessionPlaylistStore(paths.PlaylistsDirectory, M3uLocationCodecs.CreateDefault()));

        // Pre UI konteksta: čekanje na UI niti bez petlje poruka bi inače moglo da se zaglavi.
        var sessionLoad = sessionStore.LoadAsync();
        Task.WaitAll(settings.LoadAsync(), loudness.LoadAsync(), sessionLoad);

        var uiContext = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(uiContext);

        var engine = new AudioEngine();
        var selector = new NextTrackSelector(
            new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance));

        // YouTube: yt-dlp i Deno se preuzimaju u folder alata tek kad zatrebaju; pesme se skidaju u keš na disku.
        var processRunner = new ProcessRunner();
        using var toolDownloader = new HttpFileDownloader();
        using var tools = new ExternalToolManager(paths.ToolsDirectory, processRunner, toolDownloader);
        using var ytDlp = new YtDlpRunner(tools, processRunner);
        var youTubeCache = new YouTubeAudioCache(paths.CacheDirectory);
        using var youTube = new YouTubeMediaResolver(ytDlp, youTubeCache, settings.GetYouTubeCacheLimit);
        youTube.TrimCacheInBackground();

        var resolver = new MediaResolverChain([LocalFileMediaResolver.Instance, youTube]);

        // Plejer nastavlja tamo gde je stao: plejliste, queue, istorija, ciklusi, tranzicija, Shuffle i Repeat.
        var startup = PlayerStartup.FromSession(sessionLoad.Result.Snapshot, DefaultPlaylistName);
        var player = new PlayerController(
            engine,
            resolver,
            selector,
            settings,
            TimeProvider.System,
            startup,
            uiContext,
            loudness: loudness);

        // Periodično čuvanje (pad programa ne briše sesiju); interval je podešavanje i menja se odmah.
        // Raspored prozora zna samo UI, pa se dodaje snimku kontrolera.
        MainForm? mainForm = null;
        SessionSnapshot TakeSnapshot() =>
            player.GetSessionSnapshot().WithWindows(mainForm?.WindowLayout ?? startup.Session.Windows);

        var saver = new PeriodicSessionSaver(sessionStore, TakeSnapshot, TimeProvider.System, settings.GetSessionSaveOptions());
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
        }

        void OnSignInRequired(object? sender, EventArgs e) => mainForm?.ShowSignInRequired();

        void OnSessionEnding(object? sender, SessionEndingEventArgs e) => SaveBeforeSessionEnds(saver);

        settings.Changed += OnSettingsChanged;
        youTube.SignInRequired += OnSignInRequired;
        SystemEvents.SessionEnding += OnSessionEnding;
        saver.Start();

        // Metapodaci dodatih pesama (naslov, izvođač, trajanje) stižu u pozadini i idu plejeru kao izmena pesama.
        // Pri pokretanju se čitaju samo pesme koje ih još nemaju (ostale ih nose iz M3U plejlisti programa).
        var metadata = new TrackMetadataLoader(TagLibMetadataReader.Instance, player.UpdateTracks);
        metadata.EnqueueMissing(startup.GetKnownTracks());

        // Izvori pesama: lokalne putanje i YouTube linkovi (video ili plejlista).
        var importer = new TrackImporterChain(
        [
            LocalPathTrackImporter.Instance,
            new YouTubeTrackImporter(ytDlp, settings.GetYouTubePlaylistLinkMode, youTubeCache),
        ]);

        using var skin = new DefaultSkin();
        try
        {
            mainForm = new MainForm(player, settings, skin, importer, metadata, startup.Session.Windows, youTube, youTube);
            using (mainForm)
            {
                Application.Run(mainForm);
            }
        }
        finally
        {
            // Gašenje bez UI konteksta: petlja poruka je završena, a nastavci ne smeju da čekaju na nju.
            SynchronizationContext.SetSynchronizationContext(null);
            SystemEvents.SessionEnding -= OnSessionEnding;
            youTube.SignInRequired -= OnSignInRequired;
            settings.Changed -= OnSettingsChanged;
            metadata.DisposeAsync().AsTask().GetAwaiter().GetResult();
            player.DisposeAsync().AsTask().GetAwaiter().GetResult();

            // Poslednji upis posle zaustavljanja kontrolera (stanje se više ne menja), dok je pesma još u engine-u (pozicija).
            saver.DisposeAsync().AsTask().GetAwaiter().GetResult();
            loudness.DisposeAsync().AsTask().GetAwaiter().GetResult();
            engine.Dispose();
            settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    // Windows posle odgovora na ovo obaveštenje može da ugasi program bez izlaska iz petlje poruka.
    private static void SaveBeforeSessionEnds(PeriodicSessionSaver saver)
    {
        try
        {
            saver.SaveNowAsync().Wait(SessionEndingSaveTimeout);
        }
        catch (AggregateException)
        {
            // Neuspeo upis ne sme da zadrži gašenje Windowsa; ostaje poslednji periodični upis.
        }
        catch (ObjectDisposedException)
        {
            // Program se već gasi i poslednji upis je u toku.
        }
    }
}
