namespace VuknamP.UI.Visualization;

/// <summary>Jačina boje za tačku fraktala koja je pobegla posle <c>n</c> koraka (glatko, bez stepenica).</summary>
internal static class FractalColor
{
    // Izložilac krive svetline: manji od 1 ističe detalje blizu ivice, a daleka okolina ostaje tamna.
    private const float SmoothExponent = 0.75f;

    /// <summary>Glatko: <c>n + 1 − log₂(log |z|)</c>, pa kriva svetline (više detalja blizu ivice), puta svetlina.</summary>
    public static float Smooth(int iterations, float magnitudeSquared, int maxIterations, float brightness)
    {
        var smooth = iterations + 1 - MathF.Log2(MathF.Max(0.0001f, MathF.Log(magnitudeSquared) * 0.5f));
        var value = Math.Clamp(smooth / maxIterations, 0f, 1f);
        return Math.Clamp(MathF.Pow(value, SmoothExponent) * brightness, 0f, 1f);
    }

    /// <summary>Kao <see cref="Smooth"/>, ali boja kruži u trakama koje se pomeraju (za duboko zumiranje).</summary>
    public static float Banded(int iterations, double magnitudeSquared, double phase, float brightness)
    {
        var smooth = iterations + 1 - Math.Log2(Math.Max(0.0001, Math.Log(magnitudeSquared) * 0.5));
        var wave = 0.5 + (0.5 * Math.Sin((smooth * 0.22) + phase));
        return (float)Math.Clamp((0.12 + (0.72 * wave)) * brightness, 0, 1);
    }
}
