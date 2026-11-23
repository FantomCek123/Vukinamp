namespace VukinamP.UI.Windows;

/// <summary>
/// Vraćanje zapamćenog položaja prozora: prozor mora da se vidi dovoljno da se uhvati mišem. Ako je zapamćen na
/// monitoru koji više nije priključen (ili je promenjena rezolucija), premešta se na radnu površinu.
/// </summary>
public static class WindowRestore
{
    /// <summary>Koliko piksela prozora mora da bude na nekoj radnoj površini (širina i visina), da bi se uhvatio.</summary>
    public const int MinVisibleWidth = 64;

    public const int MinVisibleHeight = 16;

    /// <summary>
    /// Položaj za prozor zapamćen na <paramref name="saved"/> veličine <paramref name="size"/>: isti, ako se dovoljno
    /// vidi na nekoj od <paramref name="workingAreas"/>; inače pomeren (najmanje moguće) unutar radne površine
    /// najbližeg monitora (<paramref name="fallbackArea"/> kad nijedan nije blizu, npr. glavni monitor).
    /// </summary>
    public static Point Fit(Point saved, Size size, IReadOnlyList<Rectangle> workingAreas, Rectangle fallbackArea)
    {
        ArgumentNullException.ThrowIfNull(workingAreas);

        var bounds = new Rectangle(saved, size);
        if (workingAreas.Any(area => IsGrabbable(bounds, area)))
        {
            return saved;
        }

        var target = workingAreas.Count == 0 ? fallbackArea : Nearest(bounds, workingAreas);
        return ClampInto(bounds, target);
    }

    /// <summary>Isto, za sve monitore ovog računara.</summary>
    public static Point Fit(Point saved, Size size) =>
        Fit(saved, size, [.. Screen.AllScreens.Select(screen => screen.WorkingArea)], Screen.PrimaryScreen?.WorkingArea ?? Rectangle.Empty);

    private static bool IsGrabbable(Rectangle bounds, Rectangle area)
    {
        var visible = Rectangle.Intersect(bounds, area);
        return visible.Width >= Math.Min(MinVisibleWidth, bounds.Width) && visible.Height >= Math.Min(MinVisibleHeight, bounds.Height)

            // Vrh prozora (naslov, kojim se prozor pomera) mora da bude na površini.
            && bounds.Top >= area.Top && bounds.Top < area.Bottom;
    }

    private static Rectangle Nearest(Rectangle bounds, IReadOnlyList<Rectangle> areas)
    {
        var center = new Point(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        return areas.MinBy(area => DistanceSquared(center, area));
    }

    private static long DistanceSquared(Point point, Rectangle area)
    {
        long dx = Math.Max(Math.Max(area.Left - point.X, 0), point.X - (area.Right - 1));
        long dy = Math.Max(Math.Max(area.Top - point.Y, 0), point.Y - (area.Bottom - 1));
        return (dx * dx) + (dy * dy);
    }

    // Prozor veći od površine ostaje poravnat uz njen gornji levi ugao.
    private static Point ClampInto(Rectangle bounds, Rectangle area) => new(
        Math.Clamp(bounds.Left, area.Left, Math.Max(area.Left, area.Right - bounds.Width)),
        Math.Clamp(bounds.Top, area.Top, Math.Max(area.Top, area.Bottom - bounds.Height)));
}
