using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace VukinamP.UI.Taskbar;

/// <summary>
/// Dugmad Prev, Play/Pause i Next u pregledu glavnog prozora na traci zadataka (<c>ITaskbarList3</c>). Dodaju se kad
/// Windows javi da je napravio dugme prozora na traci (<see cref="ButtonCreatedMessage"/>): pri prvom prikazu, posle
/// povratka iz tray-a i posle ponovnog pokretanja Explorer-a. Klik stiže glavnom prozoru kao WM_COMMAND
/// (<see cref="TaskbarButtons.TryGetClicked"/>).
/// </summary>
/// <remarks>Sve ide na UI niti. Greška Windowsa ide u log, a plejer radi bez dugmadi.</remarks>
public sealed partial class TaskbarThumbButtons : IDisposable
{
    private const string ButtonCreatedMessageName = "TaskbarButtonCreated";

    private static readonly StrategyBasedComWrappers ComWrappers = new();

    private readonly nint _window;
    private readonly ILogger _logger;
    private Dictionary<TaskbarGlyph, nint> _icons = [];
    private Color _iconColor;
    private ITaskbarList3? _list;
    private bool _isAdded;
    private bool _showsPause;
    private bool _isDisposed;

    /// <param name="window">Ručka glavnog prozora.</param>
    public TaskbarThumbButtons(nint window, ILogger<TaskbarThumbButtons>? logger = null)
    {
        _window = window;
        _logger = logger ?? NullLogger<TaskbarThumbButtons>.Instance;
    }

    /// <summary>Poruka "TaskbarButtonCreated": Windows je napravio dugme prozora na traci zadataka.</summary>
    public static int ButtonCreatedMessage { get; } = (int)TaskbarNativeMethods.RegisterWindowMessage(ButtonCreatedMessageName);

    /// <summary>Da li su dugmad dodata (za testove i dijagnostiku).</summary>
    public bool IsAdded => _isAdded;

    /// <summary>Windows je napravio dugme prozora na traci: dodaje dugmad (boja znakova prati trenutnu temu).</summary>
    public void OnButtonCreated(bool showsPause)
    {
        if (_isDisposed)
        {
            return;
        }

        try
        {
            _list ??= CreateTaskbarList();
            _showsPause = showsPause;
            var oldIcons = EnsureIcons();

            // Isto dugme na traci ne prima dugmad dvaput; tada se samo osvežavaju.
            try
            {
                SetButtons(TaskbarButtons.All, add: true);
            }
            catch (COMException)
            {
                SetButtons(TaskbarButtons.All, add: false);
            }

            _isAdded = true;
            DestroyIcons(oldIcons);
            LogButtonsAdded(_logger);
        }
        catch (Exception exception) when (exception is ExternalException or InvalidCastException)
        {
            LogButtonsFailed(_logger, exception);
        }
    }

    /// <summary>Srednje dugme prikazuje Pause dok pesma svira, inače Play; Windows se zove samo kad se to promeni.</summary>
    public void Update(bool showsPause)
    {
        if (_isDisposed || !_isAdded || showsPause == _showsPause)
        {
            return;
        }

        _showsPause = showsPause;
        try
        {
            SetButtons([TaskbarButton.PlayPause], add: false);
        }
        catch (ExternalException exception)
        {
            LogButtonsFailed(_logger, exception);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _isAdded = false;
        if ((object?)_list is ComObject comObject)
        {
            comObject.FinalRelease();
        }

        _list = null;
        DestroyIcons(_icons);
        _icons = [];
    }

    private static ITaskbarList3 CreateTaskbarList()
    {
        var interfaceId = typeof(ITaskbarList3).GUID;
        Marshal.ThrowExceptionForHR(TaskbarNativeMethods.CoCreateInstance(
            in TaskbarNativeMethods.TaskbarListClassId, 0, TaskbarNativeMethods.InprocServer, in interfaceId, out var pointer));

        try
        {
            var list = (ITaskbarList3)ComWrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
            list.HrInit();
            return list;
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    private static void DestroyIcons(Dictionary<TaskbarGlyph, nint> icons)
    {
        foreach (var icon in icons.Values)
        {
            TaskbarNativeMethods.DestroyIcon(icon);
        }
    }

    // Znakovi za trenutnu temu; vraća stare ikone (zatvaraju se tek kad dugmad dobiju nove).
    private Dictionary<TaskbarGlyph, nint> EnsureIcons()
    {
        var color = TaskbarIcons.GetGlyphColor();
        if (_icons.Count > 0 && color == _iconColor)
        {
            return [];
        }

        var size = SystemInformation.SmallIconSize.Width;
        var icons = new Dictionary<TaskbarGlyph, nint>();
        foreach (var glyph in Enum.GetValues<TaskbarGlyph>())
        {
            using var bitmap = TaskbarIcons.Draw(glyph, size, color);
            icons[glyph] = bitmap.GetHicon();
        }

        var old = _icons;
        _icons = icons;
        _iconColor = color;
        return old;
    }

    private unsafe void SetButtons(IReadOnlyList<TaskbarButton> buttons, bool add)
    {
        var count = buttons.Count;
        var native = stackalloc ThumbButton[count];
        for (var i = 0; i < count; i++)
        {
            var button = buttons[i];
            native[i] = new ThumbButton
            {
                Mask = ThumbButton.MaskIcon | ThumbButton.MaskTooltip | ThumbButton.MaskFlags,
                Id = (uint)button,
                Icon = _icons[TaskbarButtons.GetGlyph(button, _showsPause)],
                Flags = ThumbButton.FlagEnabled,
            };
            native[i].SetTip(TaskbarButtons.GetToolTip(button, _showsPause));
        }

        if (add)
        {
            _list!.ThumbBarAddButtons(_window, (uint)count, native);
        }
        else
        {
            _list!.ThumbBarUpdateButtons(_window, (uint)count, native);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Dugmad na traci zadataka su postavljena.")]
    private static partial void LogButtonsAdded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dugmad na traci zadataka nisu postavljena; plejer radi bez njih.")]
    private static partial void LogButtonsFailed(ILogger logger, Exception exception);
}
