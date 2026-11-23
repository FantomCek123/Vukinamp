using System.Drawing;
using System.Runtime.InteropServices;

namespace VukinamP.VisHost;

/// <summary>
/// Okvir koji Winamp daje dodatku za ugrađeni prozor (IPC_GET_EMBEDIF): običan prozor koji menja veličinu, a dodatak u
/// njega stavlja svoj prozor za crtanje (MilkDrop, AVS). Dete se razvlači preko celog okvira, a položaj i veličina se
/// upisuju nazad u embedWindowState, pa ih dodatak sam pamti u svojim podešavanjima (kao u Winampu).
/// </summary>
internal sealed class EmbedFrame : Form
{
    private const int FlagNoResize = 0x1;
    private const int StateMe = 0;
    private const int StateFlags = 4;
    private const int StateLeft = 8;
    private const int StateTop = 12;
    private const int StateRight = 16;
    private const int StateBottom = 20;

    private static readonly Size FallbackSize = new(640, 480);
    private static readonly Size MinimumFrameSize = new(200, 150);

    private readonly IntPtr _state;
    private bool _isQuitting;

    public EmbedFrame(IntPtr state)
    {
        _state = state;
        Text = "Visualization";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.Black;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        MinimumSize = MinimumFrameSize;

        var flags = Marshal.ReadInt32(state, StateFlags);
        if ((flags & FlagNoResize) != 0)
        {
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
        }

        var bounds = Rectangle.FromLTRB(
            Marshal.ReadInt32(state, StateLeft),
            Marshal.ReadInt32(state, StateTop),
            Marshal.ReadInt32(state, StateRight),
            Marshal.ReadInt32(state, StateBottom));
        Bounds = bounds.Width >= MinimumFrameSize.Width && bounds.Height >= MinimumFrameSize.Height && IsOnScreen(bounds)
            ? bounds
            : new Rectangle(new Point(100, 100), FallbackSize);

        Marshal.WriteIntPtr(state, StateMe, Handle);
    }

    /// <summary>Korisnik je zatvorio okvir (krstić): dodatak treba ugasiti.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Dodatak se gasi: zatvaranje posle ovoga nije korisnikovo.</summary>
    public void BeginQuit() => _isQuitting = true;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (!_isQuitting && e.CloseReason == CloseReason.UserClosing)
        {
            // Dodatak gasi svoj prozor u Quit; okvir zatvara pomoćni program posle toga.
            e.Cancel = true;
            Hide();
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitChildren();
        SaveBounds();
    }

    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);
        SaveBounds();
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        // Dodatak je napravio svoj prozor u okviru: razvući ga preko celog okvira.
        if (m.Msg == NativeMethods.WM_PARENTNOTIFY && (m.WParam.ToInt32() & 0xFFFF) == NativeMethods.WM_CREATE)
        {
            BeginInvoke(FitChildren);
        }
    }

    private static bool IsOnScreen(Rectangle bounds) =>
        Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(bounds));

    private void FitChildren()
    {
        if (IsDisposed || WindowState == FormWindowState.Minimized)
        {
            return;
        }

        var client = ClientSize;
        NativeMethods.EnumChildWindows(
            Handle,
            (child, _) =>
            {
                if (NativeMethods.GetParent(child) == Handle)
                {
                    NativeMethods.MoveWindow(child, 0, 0, client.Width, client.Height, true);
                }

                return true;
            },
            IntPtr.Zero);
    }

    private void SaveBounds()
    {
        if (WindowState != FormWindowState.Normal || !Visible)
        {
            return;
        }

        Marshal.WriteInt32(_state, StateLeft, Left);
        Marshal.WriteInt32(_state, StateTop, Top);
        Marshal.WriteInt32(_state, StateRight, Right);
        Marshal.WriteInt32(_state, StateBottom, Bottom);
    }
}
