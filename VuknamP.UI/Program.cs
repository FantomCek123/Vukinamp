using VuknamP.Audio.Engine;
using VuknamP.Audio.Loudness;
using VuknamP.Core.Settings;
using VuknamP.Infrastructure.Loudness;
using VuknamP.Infrastructure.Paths;
using VuknamP.Infrastructure.Settings;
using VuknamP.Playback.Ordering;
using VuknamP.Playback.Picking;
using VuknamP.Playback.Player;
using VuknamP.Playback.Playlists;
using VuknamP.Playback.Selection;
using VuknamP.Playback.Session;
using VuknamP.Playback.Settings;
using VuknamP.Sources.Metadata;
using VuknamP.Sources.Resolving;
using VuknamP.UI.Settings;
using VuknamP.UI.Skins;

namespace VuknamP.UI;

/// <summary>Composition root: ovde se sve povezuje. Ostatak UI-ja vidi samo <see cref="IPlayer"/>.</summary>
internal static class Program
{
    private const string DefaultPlaylistName = "Playlist";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var paths = AppPaths.ForCurrentProcess();
        var catalog = new SettingsCatalog([.. PlaybackSettings.All, .. UiSettings.All]);
        var settings = new SettingsService(catalog, new JsonSettingsStore(paths.SettingsFile, catalog));
        var loudness = new LoudnessService(LoudnessAnalyzer.Instance, paths.LoudnessCacheFile);

        // Pre UI konteksta: čekanje na UI niti bez petlje poruka bi inače moglo da se zaglavi.
        Task.WaitAll(settings.LoadAsync(), loudness.LoadAsync());

        var uiContext = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(uiContext);

        var engine = new AudioEngine();
        var selector = new NextTrackSelector(
            new AutoTrackSelector(DeficitPlaylistPicker.Instance, new ShuffleTrackOrderPolicy(), SequentialTrackOrderPolicy.Instance));
        var resolver = new MediaResolverChain([LocalFileMediaResolver.Instance]);

        // Vraćanje sesije (otvorene plejliste, stanje) je korak 20; do tada plejer kreće sa jednom praznom plejlistom.
        var startup = new PlayerStartup(new PlaylistSet([Playlist.Create(DefaultPlaylistName)]), PlaybackSessionState.Initial);
        var player = new PlayerController(
            engine,
            resolver,
            selector,
            settings,
            TimeProvider.System,
            startup,
            uiContext,
            loudness: loudness);

        // Metapodaci dodatih pesama (naslov, izvođač, trajanje) stižu u pozadini i idu plejeru kao izmena pesama.
        var metadata = new TrackMetadataLoader(TagLibMetadataReader.Instance, player.UpdateTracks);

        using var skin = new DefaultSkin();
        try
        {
            using var mainForm = new MainForm(player, settings, skin, metadata);
            Application.Run(mainForm);
        }
        finally
        {
            // Gašenje bez UI konteksta: petlja poruka je završena, a nastavci ne smeju da čekaju na nju.
            SynchronizationContext.SetSynchronizationContext(null);
            metadata.DisposeAsync().AsTask().GetAwaiter().GetResult();
            player.DisposeAsync().AsTask().GetAwaiter().GetResult();
            loudness.DisposeAsync().AsTask().GetAwaiter().GetResult();
            engine.Dispose();
            settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
