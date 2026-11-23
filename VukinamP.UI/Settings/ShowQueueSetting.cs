using VukinamP.Core.Settings;

namespace VukinamP.UI.Settings;

/// <summary>
/// Da li prozor plejliste prikazuje queue. Podrazumevano ne: queue radi i kad se ne vidi (pesme u njemu imaju broj
/// u plejlisti, a dodavanje se javlja u natpisu glavnog prozora).
/// </summary>
public sealed class ShowQueueSetting : BooleanSetting
{
    private const int DisplayOrder = 100;

    private ShowQueueSetting()
        : base(
            key: "playlist.showQueue",
            group: SettingGroups.Player,
            displayName: "Show queue",
            defaultValue: false,
            description: "Shows the queue below the playlist. When hidden, queued tracks are marked with their number "
                + "in the playlist and adding to the queue is announced in the main window.",
            order: DisplayOrder)
    {
    }

    public static ShowQueueSetting Instance { get; } = new();
}
