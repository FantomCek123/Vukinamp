using System.Drawing;

namespace VukinamP.UI.MainWindow;

/// <summary>
/// Položaj klizača slajdera i traka pozicije (čiste funkcije). Udeo 0 je klizač skroz levo, 1 skroz desno; klik
/// postavlja sredinu klizača na miš, kao u Winampu.
/// </summary>
public static class SliderGeometry
{
    /// <summary>Balans bliži sredini od ovoga se zaključava na sredinu, da se centar lako pogodi mišem.</summary>
    public const float BalanceSnap = 0.08f;

    /// <summary>Granice klizača za dati udeo (0–1), vertikalno centrirane u traci.</summary>
    public static Rectangle GetThumb(Rectangle track, Size thumb, double fraction)
    {
        var travel = Math.Max(0, track.Width - thumb.Width);
        var left = track.X + (int)Math.Round(Math.Clamp(fraction, 0, 1) * travel);
        var top = track.Y + ((track.Height - thumb.Height) / 2);
        return new Rectangle(left, top, thumb.Width, thumb.Height);
    }

    /// <summary>Udeo (0–1) kad je sredina klizača na <paramref name="x"/>.</summary>
    public static double GetFraction(Rectangle track, Size thumb, int x)
    {
        var travel = track.Width - thumb.Width;
        if (travel <= 0)
        {
            return 0;
        }

        var left = x - track.X - (thumb.Width / 2.0);
        return Math.Clamp(left / travel, 0, 1);
    }

    /// <summary>Balans (−1 levo, 1 desno) iz udela klizača, sa zaključavanjem na sredinu.</summary>
    public static float BalanceFromFraction(double fraction)
    {
        var balance = (float)((Math.Clamp(fraction, 0, 1) * 2) - 1);
        return Math.Abs(balance) < BalanceSnap ? 0f : balance;
    }

    /// <summary>Udeo klizača za balans.</summary>
    public static double FractionFromBalance(float balance) => (Math.Clamp(balance, -1f, 1f) + 1) / 2.0;

    /// <summary>Udeo pozicije u pesmi; null kad trajanje nije poznato.</summary>
    public static double? PositionFraction(TimeSpan position, TimeSpan? duration) =>
        duration is { } known && known > TimeSpan.Zero
            ? Math.Clamp(position / known, 0, 1)
            : null;
}
