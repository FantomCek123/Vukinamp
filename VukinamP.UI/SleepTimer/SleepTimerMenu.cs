using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Sleep;
using VukinamP.UI.Errors;
using VukinamP.UI.PlaylistWindow;
using VukinamP.UI.Settings;

namespace VukinamP.UI.SleepTimer;

/// <summary>
/// Podmeni "Sleep timer": ponuđena vremena, "Custom…", "After current track", šta se radi na kraju (pauza ili izlaz;
/// podešavanje <see cref="SleepTimerActionSetting"/>) i isključivanje sa preostalim vremenom. Glavni meni i meni u
/// tray-u imaju svaki svoj primerak (stavka menija može da ima samo jednog roditelja).
/// </summary>
internal sealed class SleepTimerMenu : IDisposable
{
    private const string RootText = "Sleep timer";
    private const string CustomText = "Custom…";
    private const string CustomPromptTitle = "Sleep timer";
    private const string CustomPromptLabel = "Pause after this many minutes:";
    private const string AfterTrackText = "After current track";
    private const string PauseText = "Then pause";
    private const string ExitText = "Then exit VukinamP";
    private const string TurnOffText = "Turn off";
    private static readonly System.Text.CompositeFormat TurnOffFormat = System.Text.CompositeFormat.Parse("Turn off ({0})");
    private const string InvalidMinutesText = "Enter a whole number of minutes, from 1 to 1440.";
    private static readonly TimeSpan DefaultCustom = TimeSpan.FromHours(1);

    private readonly IPlayer _player;
    private readonly ISettings _settings;
    private readonly Func<IWin32Window?> _owner;
    private readonly Action<string> _showNotice;
    private readonly ToolStripMenuItem _afterTrack;
    private readonly ToolStripMenuItem _pause;
    private readonly ToolStripMenuItem _exit;
    private readonly ToolStripMenuItem _turnOff;

    /// <param name="owner">Prozor za dijalog "Custom…" (null: bez vlasnika, npr. dok je prozor u tray-u).</param>
    /// <param name="showNotice">Kratko obaveštenje u natpisu glavnog prozora.</param>
    public SleepTimerMenu(IPlayer player, ISettings settings, Func<IWin32Window?> owner, Action<string> showNotice)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(showNotice);

        _player = player;
        _settings = settings;
        _owner = owner;
        _showNotice = showNotice;

        Root = new ToolStripMenuItem(RootText);
        foreach (var preset in SleepTimerText.Presets)
        {
            var item = new ToolStripMenuItem(SleepTimerText.FormatPreset(preset));
            item.Click += (_, _) => Start(SleepTimerRequest.AfterTime(preset));
            Root.DropDownItems.Add(item);
        }

        var custom = new ToolStripMenuItem(CustomText);
        custom.Click += (_, _) => AskCustom();
        _afterTrack = new ToolStripMenuItem(AfterTrackText);
        _afterTrack.Click += (_, _) => Start(SleepTimerRequest.AfterTrack());
        _pause = new ToolStripMenuItem(PauseText);
        _pause.Click += (_, _) => _settings.Set(SleepTimerActionSetting.Instance, SleepTimerAction.Pause);
        _exit = new ToolStripMenuItem(ExitText);
        _exit.Click += (_, _) => _settings.Set(SleepTimerActionSetting.Instance, SleepTimerAction.Exit);
        _turnOff = new ToolStripMenuItem(TurnOffText);
        _turnOff.Click += (_, _) => TurnOff();

        Root.DropDownItems.AddRange(
        [
            custom, _afterTrack, new ToolStripSeparator(), _pause, _exit, new ToolStripSeparator(), _turnOff,
        ]);
        Root.DropDownOpening += (_, _) => UpdateItems();
        UpdateItems();
    }

    public ToolStripMenuItem Root { get; }

    /// <summary>Zatvara podmeni sa svim stavkama (i kad ga je meni u kom je već zatvorio).</summary>
    public void Dispose()
    {
        _afterTrack.Dispose();
        _pause.Dispose();
        _exit.Dispose();
        _turnOff.Dispose();
        Root.Dispose();
    }

    private void UpdateItems()
    {
        var timer = _player.Snapshot.SleepTimer;
        var action = _settings.GetValue(SleepTimerActionSetting.Instance);

        Root.Checked = timer is not null;
        _afterTrack.Checked = timer is { Mode: SleepTimerMode.AfterTrack };
        _pause.Checked = action == SleepTimerAction.Pause;
        _exit.Checked = action == SleepTimerAction.Exit;
        _turnOff.Enabled = timer is not null;
        _turnOff.Text = timer is null
            ? TurnOffText
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, TurnOffFormat, SleepTimerText.Describe(timer));
    }

    private void Start(SleepTimerRequest request)
    {
        _player.StartSleepTimer(request);
        _showNotice(SleepTimerText.Started(request));
    }

    private void TurnOff()
    {
        _player.CancelSleepTimer();
        _showNotice(SleepTimerText.TurnedOffText);
    }

    private void AskCustom()
    {
        var owner = _owner();
        var initial = ((int)DefaultCustom.TotalMinutes).ToString(System.Globalization.CultureInfo.CurrentCulture);
        var text = TextPrompt.Ask(owner, CustomPromptTitle, CustomPromptLabel, initial);
        if (text is null)
        {
            return;
        }

        if (SleepTimerText.ParseMinutes(text) is { } duration)
        {
            Start(SleepTimerRequest.AfterTime(duration));
        }
        else
        {
            UserMessages.ShowWarning(owner, InvalidMinutesText);
        }
    }
}
