namespace VukinamP.UI.Tray;

/// <summary>
/// Ikona plejera u tray-u (oblast obaveštenja), vidljiva dok program radi: levi klik vraća prozor, desni otvara meni
/// (Play/Pause, Prev, Next, Stop, sleep timer, Exit). Opis je naslov prozora (trenutna pesma).
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _icon;

    public TrayIcon(ContextMenuStrip menu, string text)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(text);

        _icon = Shell.AppIcon.Load(SystemInformation.SmallIconSize);
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            ContextMenuStrip = menu,
            Text = TrayText.Fit(text),
        };
        _notifyIcon.MouseClick += OnMouseClick;
        _notifyIcon.Visible = true;
    }

    /// <summary>Levi klik na ikonu: prozor treba vratiti i aktivirati.</summary>
    public event EventHandler? RestoreRequested;

    public string Text
    {
        get => _notifyIcon.Text;
        set
        {
            var text = TrayText.Fit(value ?? string.Empty);
            if (!string.Equals(_notifyIcon.Text, text, StringComparison.Ordinal))
            {
                _notifyIcon.Text = text;
            }
        }
    }

    public void Dispose()
    {
        // Bez skrivanja ikona ostaje u tray-u dok miš ne pređe preko nje.
        _notifyIcon.Visible = false;
        _notifyIcon.MouseClick -= OnMouseClick;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }

    private void OnMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            RestoreRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
