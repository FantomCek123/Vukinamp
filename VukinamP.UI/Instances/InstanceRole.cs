namespace VukinamP.UI.Instances;

/// <summary>Kako se pokretanje završilo.</summary>
public enum InstanceRole
{
    /// <summary>Prva instanca: program radi dalje.</summary>
    Primary,

    /// <summary>Program već radi; izvori su mu predati, a ovaj proces izlazi.</summary>
    Forwarded,

    /// <summary>Program već radi, ali se nije javio na vreme (zaglavljen ili se dugo gasi).</summary>
    Unresponsive,
}
