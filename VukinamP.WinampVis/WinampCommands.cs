namespace VukinamP.WinampVis;

/// <summary>Winamp WM_COMMAND komande plejera koje dodaci šalju Winampu (npr. MilkDrop tasteri z, x, c, v, b).</summary>
public static class WinampCommands
{
    public const int Previous = 40044;

    public const int Play = 40045;

    public const int Pause = 40046;

    public const int Stop = 40047;

    public const int Next = 40048;

    /// <summary>Da li je komanda jedna od komandi plejera iznad.</summary>
    public static bool IsPlayerCommand(int command) => command is >= Previous and <= Next;
}
