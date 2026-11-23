namespace VukinamP.UI.Windows;

/// <summary>
/// Lepljenje prozora kao u Winampu (čiste funkcije, u pikselima ekrana): prozor koji se vuče blizu ivice drugog prozora
/// ili ekrana "skoči" na nju; prozori koji se dodiruju su zalepljeni i kreću se zajedno, a posle promene veličine
/// glavnog prozora (Ctrl+D) drugi prozor ostaje zalepljen na istoj strani.
/// </summary>
public static class WindowSnap
{
    /// <summary>Koliko blizu (u pikselima) ivica privlači prozor.</summary>
    public const int DefaultDistance = 10;

    /// <summary>
    /// Položaj prozora koji se vuče posle lepljenja: po svakoj osi bira se najbliža ivica drugih prozora (spolja: jedan do
    /// drugog; ili poravnate ivice) ili radne površine ekrana (iznutra), ako je bliža od <paramref name="distance"/>.
    /// </summary>
    public static Rectangle Snap(Rectangle moving, IEnumerable<Rectangle> windows, Rectangle workArea, int distance = DefaultDistance)
    {
        ArgumentNullException.ThrowIfNull(windows);

        int? bestX = null;
        int? bestY = null;

        void ConsiderX(int delta)
        {
            if (Math.Abs(delta) <= distance && (bestX is null || Math.Abs(delta) < Math.Abs(bestX.Value)))
            {
                bestX = delta;
            }
        }

        void ConsiderY(int delta)
        {
            if (Math.Abs(delta) <= distance && (bestY is null || Math.Abs(delta) < Math.Abs(bestY.Value)))
            {
                bestY = delta;
            }
        }

        foreach (var target in windows)
        {
            var overlapsVertically = moving.Top < target.Bottom && moving.Bottom > target.Top;
            var overlapsHorizontally = moving.Left < target.Right && moving.Right > target.Left;
            var nearVertically = Math.Abs(moving.Top - target.Bottom) <= distance || Math.Abs(moving.Bottom - target.Top) <= distance;
            var nearHorizontally = Math.Abs(moving.Left - target.Right) <= distance || Math.Abs(moving.Right - target.Left) <= distance;

            // Jedan pored drugog (levo ili desno), kad se preklapaju po visini; poravnanje leve ili desne ivice samo kad je
            // prozor iznad ili ispod drugog, ne kad leži preko njega.
            if (overlapsVertically)
            {
                ConsiderX(target.Right - moving.Left);
                ConsiderX(target.Left - moving.Right);
            }

            if (nearVertically && (overlapsHorizontally || nearHorizontally))
            {
                ConsiderX(target.Left - moving.Left);
                ConsiderX(target.Right - moving.Right);
            }

            if (overlapsHorizontally)
            {
                ConsiderY(target.Bottom - moving.Top);
                ConsiderY(target.Top - moving.Bottom);
            }

            if (nearHorizontally && (overlapsVertically || nearVertically))
            {
                ConsiderY(target.Top - moving.Top);
                ConsiderY(target.Bottom - moving.Bottom);
            }
        }

        ConsiderX(workArea.Left - moving.Left);
        ConsiderX(workArea.Right - moving.Right);
        ConsiderY(workArea.Top - moving.Top);
        ConsiderY(workArea.Bottom - moving.Bottom);

        moving.Offset(bestX ?? 0, bestY ?? 0);
        return moving;
    }

    /// <summary>Razmak između dva prozora: veći od vodoravnog i uspravnog razmaka; 0 kad se dodiruju ili preklapaju.</summary>
    public static int Gap(Rectangle first, Rectangle second)
    {
        var horizontal = Math.Max(0, Math.Max(first.Left - second.Right, second.Left - first.Right));
        var vertical = Math.Max(0, Math.Max(first.Top - second.Bottom, second.Top - first.Bottom));
        return Math.Max(horizontal, vertical);
    }

    /// <summary>Strana na kojoj <paramref name="other"/> dodiruje <paramref name="main"/> (ivica uz ivicu, sa preklapanjem).</summary>
    public static DockSide GetDockSide(Rectangle main, Rectangle other)
    {
        var overlapsHorizontally = other.Left < main.Right && other.Right > main.Left;
        var overlapsVertically = other.Top < main.Bottom && other.Bottom > main.Top;

        if (overlapsHorizontally && other.Top == main.Bottom)
        {
            return DockSide.Below;
        }

        if (overlapsHorizontally && other.Bottom == main.Top)
        {
            return DockSide.Above;
        }

        if (overlapsVertically && other.Left == main.Right)
        {
            return DockSide.Right;
        }

        if (overlapsVertically && other.Right == main.Left)
        {
            return DockSide.Left;
        }

        return DockSide.None;
    }

    /// <summary>
    /// Novi položaj zalepljenog prozora posle promene glavnog (pomeranje ili promena veličine): ostaje na istoj strani, a
    /// pomak duž ivice se menja srazmerno veličini glavnog prozora (poravnate leve ivice ostaju poravnate).
    /// </summary>
    public static Point Reattach(DockSide side, Rectangle oldMain, Rectangle oldOther, Rectangle newMain, Size newOtherSize) => side switch
    {
        DockSide.Below => new Point(newMain.Left + Scale(oldOther.Left - oldMain.Left, newMain.Width, oldMain.Width), newMain.Bottom),
        DockSide.Above => new Point(newMain.Left + Scale(oldOther.Left - oldMain.Left, newMain.Width, oldMain.Width), newMain.Top - newOtherSize.Height),
        DockSide.Right => new Point(newMain.Right, newMain.Top + Scale(oldOther.Top - oldMain.Top, newMain.Height, oldMain.Height)),
        DockSide.Left => new Point(newMain.Left - newOtherSize.Width, newMain.Top + Scale(oldOther.Top - oldMain.Top, newMain.Height, oldMain.Height)),
        _ => oldOther.Location,
    };

    private static int Scale(int offset, int newLength, int oldLength) =>
        oldLength <= 0 ? offset : (int)Math.Round((double)offset * newLength / oldLength);
}
