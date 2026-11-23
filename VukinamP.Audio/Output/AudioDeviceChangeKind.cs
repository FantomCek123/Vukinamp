namespace VukinamP.Audio.Output;

/// <summary>Kakva promena audio uređaja je stigla od Windowsa.</summary>
public enum AudioDeviceChangeKind
{
    /// <summary>Promenjen je podrazumevani izlazni uređaj (npr. utaknute ili izvučene slušalice).</summary>
    DefaultDeviceChanged,

    /// <summary>Uređaj je dodat, uklonjen, uključen ili isključen.</summary>
    DeviceListChanged,
}
