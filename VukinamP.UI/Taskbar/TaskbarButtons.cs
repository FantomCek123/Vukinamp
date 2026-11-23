using VukinamP.Playback.Player;

namespace VukinamP.UI.Taskbar;

/// <summary>Pravila dugmadi u pregledu prozora na traci zadataka (bez Windowsa, zbog testova).</summary>
public static class TaskbarButtons
{
    /// <summary>Gornja reč <c>wParam</c>-a poruke WM_COMMAND kad je kliknuto dugme pregleda (THBN_CLICKED).</summary>
    public const int ClickedNotification = 0x1800;

    private const int WordBits = 16;
    private const int WordMask = 0xFFFF;

    public static IReadOnlyList<TaskbarButton> All { get; } = [TaskbarButton.Previous, TaskbarButton.PlayPause, TaskbarButton.Next];

    /// <summary>Srednje dugme pokazuje Pause dok pesma svira ili se otvara, inače Play.</summary>
    public static bool ShowsPause(PlayerStatus status) => status is PlayerStatus.Playing or PlayerStatus.Loading;

    public static TaskbarGlyph GetGlyph(TaskbarButton button, bool showsPause) => button switch
    {
        TaskbarButton.Previous => TaskbarGlyph.Previous,
        TaskbarButton.PlayPause => showsPause ? TaskbarGlyph.Pause : TaskbarGlyph.Play,
        TaskbarButton.Next => TaskbarGlyph.Next,
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Nepoznato dugme."),
    };

    public static string GetToolTip(TaskbarButton button, bool showsPause) => button switch
    {
        TaskbarButton.Previous => "Previous",
        TaskbarButton.PlayPause => showsPause ? "Pause" : "Play",
        TaskbarButton.Next => "Next",
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Nepoznato dugme."),
    };

    /// <summary>Dugme iz <c>wParam</c>-a poruke WM_COMMAND, ako je to klik na dugme pregleda.</summary>
    public static bool TryGetClicked(nint wParam, out TaskbarButton button)
    {
        var value = (long)wParam;
        var notification = (int)((value >> WordBits) & WordMask);
        var id = (int)(value & WordMask);

        if (notification == ClickedNotification && Enum.IsDefined((TaskbarButton)id))
        {
            button = (TaskbarButton)id;
            return true;
        }

        button = default;
        return false;
    }

    /// <summary>Komanda plejeru za kliknuto dugme (srednje: Play ili Pause, kao taster Play/Pause).</summary>
    public static void Execute(IPlayer player, TaskbarButton button)
    {
        ArgumentNullException.ThrowIfNull(player);

        switch (button)
        {
            case TaskbarButton.Previous:
                player.Previous();
                break;
            case TaskbarButton.PlayPause:
                player.PlayPause();
                break;
            case TaskbarButton.Next:
                player.Next();
                break;
        }
    }
}
