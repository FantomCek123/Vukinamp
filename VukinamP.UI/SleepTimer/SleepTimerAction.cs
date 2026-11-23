namespace VukinamP.UI.SleepTimer;

/// <summary>Šta se radi kad sleep timer istekne (plejer je tada već pauziran ili stao posle pesme).</summary>
public enum SleepTimerAction
{
    /// <summary>Plejer ostaje pauziran (posle pesme: zaustavljen, a Play pušta sledeću).</summary>
    Pause,

    /// <summary>Program se zatvara.</summary>
    Exit,
}
