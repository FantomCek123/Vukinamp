namespace VukinamP.Playback.Sleep;

/// <summary>Kada sleep timer ističe.</summary>
public enum SleepTimerMode
{
    /// <summary>Posle zadatog vremena (sat na zidu, ne vreme reprodukcije); pred kraj se zvuk utišava.</summary>
    AfterTime,

    /// <summary>Kad se završi pesma koja svira; sledeća ne kreće.</summary>
    AfterTrack,
}
