using VuknamP.Core.Settings;
using VuknamP.Playback.Player;
using VuknamP.Playback.Settings;

namespace VuknamP.UI;

/// <summary>Tasteri plejera koji rade u svakom prozoru, kao u Winampu: Z, X, C, V, B i strelice levo i desno.</summary>
internal static class TransportKeys
{
    /// <summary>Izvršava komandu ako je taster njen; vraća da li je taster obrađen.</summary>
    public static bool TryHandle(IPlayer player, ISettings settings, Keys keyData)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(settings);

        switch (keyData)
        {
            case Keys.Z:
                player.Previous();
                return true;
            case Keys.X:
                player.Play();
                return true;
            case Keys.C:
                TogglePause(player);
                return true;
            case Keys.V:
                player.Stop();
                return true;
            case Keys.B:
                player.Next();
                return true;
            case Keys.Left:
                player.SeekBy(-settings.GetSeekStep());
                return true;
            case Keys.Right:
                player.SeekBy(settings.GetSeekStep());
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
