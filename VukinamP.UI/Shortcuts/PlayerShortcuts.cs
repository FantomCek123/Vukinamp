using VukinamP.Core.Settings;
using VukinamP.Playback.Player;
using VukinamP.Playback.Settings;

namespace VukinamP.UI.Shortcuts;

/// <summary>Radnje plejera koje su iste u oba prozora (Prev, Play, Pause, Stop, Next, premotavanje, Mute).</summary>
internal static class PlayerShortcuts
{
    /// <summary>Izvršava radnju ako je radnja plejera; vraća da li je izvršena.</summary>
    public static bool TryExecute(IPlayer player, ISettings settings, ShortcutAction action)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);

        switch (action)
        {
            case ShortcutAction.Previous:
                player.Previous();
                return true;
            case ShortcutAction.Play:
                player.Play();
                return true;
            case ShortcutAction.Pause:
                TogglePause(player);
                return true;
            case ShortcutAction.Stop:
                player.Stop();
                return true;
            case ShortcutAction.Next:
                player.Next();
                return true;
            case ShortcutAction.SeekBackward:
                player.SeekBy(-settings.GetSeekStep());
                return true;
            case ShortcutAction.SeekForward:
                player.SeekBy(settings.GetSeekStep());
                return true;
            case ShortcutAction.ToggleMute:
                player.SetMuted(!player.Snapshot.IsMuted);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Pause kao u Winampu: pauzira pesmu koja svira, a pauziranu nastavlja.</summary>
    public static void TogglePause(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        switch (player.Snapshot.Status)
        {
            case PlayerStatus.Playing:
                player.Pause();
                break;
            case PlayerStatus.Paused:
                player.Play();
                break;
        }
    }
}
