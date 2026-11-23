namespace VukinamP.UI.Settings;

/// <summary>Šta pokazuje mali displej vizuelizacije u glavnom prozoru (klik na njega ide redom kroz sve).</summary>
public enum VisualizationMode
{
    /// <summary>Stubići spektra, kao Winamp "Spectrum analyzer".</summary>
    Spectrum,

    /// <summary>Talasni oblik zvuka, kao Winamp "Oscilloscope".</summary>
    Oscilloscope,

    Off,
}
