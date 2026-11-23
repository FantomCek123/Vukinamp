using VukinamP.UI.Shortcuts;
using VukinamP.Video.Settings;

namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Meni prozora "Video" (desni klik ili dugme menija, kao u Winampu): ceo ekran, odnos stranica, kašnjenje zvuka,
/// titlovi (učitavanje, prikaz, kašnjenje), snimak slike, uvek na vrhu (svi prozori) i strana "Video" u podešavanjima.
/// Štiklirane stavke prate stanje pri otvaranju.
/// </summary>
public sealed class VideoMenu : IDisposable
{
    private const string MenuKeySeparator = "\t";
    private const string NoSubtitlesText = "No subtitles";
    private const string CheckOnlineText = "Check for subtitles online";
    private const string AllText = "All";
    private const string LyricsSuffix = " (lyrics)";

    private static readonly VideoAspectRatio[] AspectRatios =
        [VideoAspectRatio.Auto, VideoAspectRatio.Wide, VideoAspectRatio.Standard, VideoAspectRatio.Stretch];

    private readonly VideoPresenter _presenter;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _fullscreen;
    private readonly ToolStripMenuItem _delayValue;
    private readonly ToolStripMenuItem _snapshot;
    private readonly ToolStripMenuItem _alwaysOnTop;
    private readonly ToolStripMenuItem _showSubtitles;
    private readonly ToolStripMenuItem _subtitleFile;
    private readonly ToolStripMenuItem _subtitleDelayValue;
    private readonly ToolStripMenuItem _subtitleLater;
    private readonly ToolStripMenuItem _subtitleEarlier;
    private readonly ToolStripMenuItem _subtitleReset;
    private readonly ToolStripMenuItem? _checkOnline;
    private readonly ToolStripMenuItem? _findManually;
    private readonly List<(VideoAspectRatio Mode, ToolStripMenuItem Item)> _aspectItems = [];

    /// <param name="saveFile">Čuva kopiju fajla koji svira ("Save file…", Ctrl+S); bez nje stavke nema.</param>
    public VideoMenu(VideoPresenter presenter, bool canOpenOptions, Action? saveFile = null)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        _presenter = presenter;

        _fullscreen = Item("Fullscreen", ShortcutAction.ToggleFullscreen, presenter.ToggleFullscreen);

        var aspect = new ToolStripMenuItem(WithKey("Aspect ratio", ShortcutAction.CycleAspectRatio));
        foreach (var mode in AspectRatios)
        {
            var item = new ToolStripMenuItem(VideoText.GetAspectRatioName(mode));
            item.Click += (_, _) => presenter.SetAspectRatio(mode);
            aspect.DropDownItems.Add(item);
            _aspectItems.Add((mode, item));
        }

        var delay = new ToolStripMenuItem("Audio delay");
        _delayValue = new ToolStripMenuItem(AudioDelayText.Format(0)) { Enabled = false };
        delay.DropDownItems.AddRange(
        [
            _delayValue,
            new ToolStripSeparator(),
            Item("Increase (sound later)", ShortcutAction.AudioDelayIncrease, () => presenter.StepAudioDelay(1)),
            Item("Decrease (sound earlier)", ShortcutAction.AudioDelayDecrease, () => presenter.StepAudioDelay(-1)),
            Item("Reset", ShortcutAction.AudioDelayReset, () => presenter.StepAudioDelay(0)),
        ]);

        var subtitles = new ToolStripMenuItem("Subtitles");
        _showSubtitles = Item("Show subtitles", ShortcutAction.None, presenter.ToggleSubtitles);
        _subtitleFile = new ToolStripMenuItem(NoSubtitlesText) { Enabled = false };
        _subtitleDelayValue = new ToolStripMenuItem(AudioDelayText.FormatSubtitle(0)) { Enabled = false };
        _subtitleLater = Item("Delay + (subtitles later)", ShortcutAction.SubtitleDelayIncrease, () => presenter.StepSubtitleDelay(1));
        _subtitleEarlier = Item("Delay − (subtitles earlier)", ShortcutAction.SubtitleDelayDecrease, () => presenter.StepSubtitleDelay(-1));
        _subtitleReset = Item("Reset delay", ShortcutAction.None, () => presenter.StepSubtitleDelay(0));
        subtitles.DropDownItems.Add(Item("Load subtitles…", ShortcutAction.None, presenter.ChooseSubtitles));

        // Kao u BS.Playeru: "Check for subtitles online" sa servisima i "All", pa ručna pretraga.
        if (presenter.OnlineProviders.Count > 0)
        {
            _checkOnline = new ToolStripMenuItem(CheckOnlineText);
            foreach (var provider in presenter.OnlineProviders)
            {
                var item = new ToolStripMenuItem(provider.IsForLyrics ? provider.Name + LyricsSuffix : provider.Name);
                item.Click += (_, _) => presenter.SearchSubtitlesOnline(provider);
                _checkOnline.DropDownItems.Add(item);
            }

            var all = new ToolStripMenuItem(AllText);
            all.Click += (_, _) => presenter.SearchSubtitlesOnline(null);
            _checkOnline.DropDownItems.AddRange([new ToolStripSeparator(), all]);

            _findManually = Item("Find subtitles manually…", ShortcutAction.None, presenter.FindSubtitlesManually);
            subtitles.DropDownItems.AddRange([_checkOnline, _findManually]);
        }

        subtitles.DropDownItems.AddRange(
        [
            _showSubtitles,
            new ToolStripSeparator(),
            _subtitleFile,
            _subtitleDelayValue,
            _subtitleLater,
            _subtitleEarlier,
            _subtitleReset,
        ]);

        _snapshot = Item("Take snapshot", ShortcutAction.TakeSnapshot, () => _ = presenter.TakeSnapshotAsync());
        _alwaysOnTop = Item("Always on top", ShortcutAction.ToggleAlwaysOnTop, presenter.ToggleAlwaysOnTop);

        _menu.Items.AddRange([_fullscreen, aspect, new ToolStripSeparator(), delay, subtitles, _snapshot]);
        if (saveFile is not null)
        {
            _menu.Items.Add(Item("Save file…", ShortcutAction.SaveFile, saveFile));
        }

        _menu.Items.Add(_alwaysOnTop);

        if (canOpenOptions)
        {
            var options = new ToolStripMenuItem("Video options…");
            options.Click += (_, _) => presenter.OpenOptions();
            _menu.Items.AddRange([new ToolStripSeparator(), options]);
        }

        MenuShortcutText.Apply(_menu.Items);
        _menu.Opening += (_, _) => UpdateItems();
    }

    /// <summary>Stavke menija (za testove).</summary>
    public ToolStripItemCollection Items => _menu.Items;

    public void Show(Point screen) => _menu.Show(screen);

    public void Dispose() => _menu.Dispose();

    /// <summary>Štiklirane i dostupne stavke po trenutnom stanju.</summary>
    public void UpdateItems()
    {
        _fullscreen.Checked = _presenter.IsFullscreen;
        _snapshot.Enabled = _presenter.HasPicture;
        _alwaysOnTop.Checked = _presenter.IsAlwaysOnTop;
        _delayValue.Text = AudioDelayText.Format(_presenter.AudioDelayMilliseconds);

        var subtitlePath = _presenter.SubtitlePath;
        var hasSubtitles = subtitlePath is not null;
        _showSubtitles.Checked = _presenter.AreSubtitlesShown;
        _subtitleFile.Text = hasSubtitles ? Path.GetFileName(subtitlePath)! : NoSubtitlesText;
        _subtitleDelayValue.Text = AudioDelayText.FormatSubtitle(_presenter.SubtitleDelayMilliseconds);
        _subtitleDelayValue.Visible = hasSubtitles;
        _subtitleLater.Enabled = hasSubtitles;
        _subtitleEarlier.Enabled = hasSubtitles;
        _subtitleReset.Enabled = hasSubtitles;

        // Pretraga na internetu traži pesmu koja svira (titlovi za video, tekst za pesmu bez slike).
        var canSearch = _presenter.CanLoadSubtitles;
        _checkOnline?.Enabled = canSearch;
        _findManually?.Enabled = canSearch;

        var current = _presenter.AspectRatio;
        foreach (var (mode, item) in _aspectItems)
        {
            item.Checked = mode == current;
        }
    }

    private static string WithKey(string text, ShortcutAction action)
    {
        var key = ShortcutCatalog.GetKeyText(action);
        return key.Length == 0 ? text : text + MenuKeySeparator + key;
    }

    private static ToolStripMenuItem Item(string text, ShortcutAction action, Action click)
    {
        var item = new ToolStripMenuItem(WithKey(text, action));
        item.Click += (_, _) => click();
        return item;
    }
}
