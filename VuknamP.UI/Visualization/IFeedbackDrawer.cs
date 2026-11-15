namespace VuknamP.UI.Visualization;

/// <summary>
/// Crta oblik u <see cref="FeedbackVisualizer"/> umesto talasa (3D žice, zvezde, drvo, IFS fraktal, čestice); tok
/// motora posle toga razvlači i gasi ono što je nacrtano. Može da ima svoje stanje (zvezde, čestice).
/// </summary>
public interface IFeedbackDrawer
{
    void Draw(FeedbackVisualizer canvas, ReadOnlySpan<float> waveform, ReadOnlySpan<float> spectrum, float bass, float seconds);
}
