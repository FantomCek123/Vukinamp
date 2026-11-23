using System.Drawing;

namespace VukinamP.UI.PlaylistWindow;

/// <summary>
/// Raspored kartica plejlisti u traci (čiste funkcije, u pikselima skina): kartice slede jedna za drugom, skroz desno
/// je kockica tranzicije (uključena/isključena), levo od nje dugme "+", a kad kartice ne staju, traka se pomera
/// (izabrana kartica se drži vidljivom).
/// </summary>
public static class TabStripLayout
{
    public const int AddButtonWidth = 14;
    public const int TransitionToggleWidth = 14;
    public const int TabGap = 1;
    public const int MinTabWidth = 30;
    public const int MaxTabWidth = 90;
    public const int TabPadding = 10;

    /// <summary>Širina kartice za tekst širine <paramref name="textWidth"/>.</summary>
    public static int GetTabWidth(float textWidth) =>
        Math.Clamp((int)Math.Ceiling(textWidth) + TabPadding, MinTabWidth, MaxTabWidth);

    /// <summary>Kockica tranzicije skroz desno u traci širine <paramref name="stripWidth"/> i visine <paramref name="height"/>.</summary>
    public static Rectangle GetTransitionToggle(int stripWidth, int height) =>
        new(Math.Max(0, stripWidth - TransitionToggleWidth), 0, Math.Min(TransitionToggleWidth, stripWidth), height);

    /// <summary>Dugme "+" levo od kockice tranzicije.</summary>
    public static Rectangle GetAddButton(int stripWidth, int height) =>
        new(Math.Max(0, stripWidth - TransitionToggleWidth - TabGap - AddButtonWidth), 0, AddButtonWidth, height);

    /// <summary>Širina prostora za kartice (bez dugmeta "+" i kockice tranzicije).</summary>
    public static int GetTabsAreaWidth(int stripWidth) =>
        Math.Max(0, stripWidth - TransitionToggleWidth - TabGap - AddButtonWidth - TabGap);

    /// <summary>Granice kartica bez pomeranja (prva kartica na x = 0).</summary>
    public static IReadOnlyList<Rectangle> GetTabBounds(IReadOnlyList<int> widths, int height)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var bounds = new Rectangle[widths.Count];
        var x = 0;
        for (var i = 0; i < widths.Count; i++)
        {
            bounds[i] = new Rectangle(x, 0, widths[i], height);
            x += widths[i] + TabGap;
        }

        return bounds;
    }

    /// <summary>Ukupna širina svih kartica.</summary>
    public static int GetTotalWidth(IReadOnlyList<int> widths)
    {
        ArgumentNullException.ThrowIfNull(widths);

        return widths.Count == 0 ? 0 : widths.Sum() + ((widths.Count - 1) * TabGap);
    }

    /// <summary>Pomak koji drži karticu <paramref name="index"/> u celini vidljivom, počevši od pomaka <paramref name="offset"/>.</summary>
    public static int ScrollToTab(IReadOnlyList<int> widths, int index, int areaWidth, int offset)
    {
        ArgumentNullException.ThrowIfNull(widths);

        if (index < 0 || index >= widths.Count)
        {
            return ClampOffset(widths, areaWidth, offset);
        }

        var bounds = GetTabBounds(widths, 0)[index];
        if (bounds.Left < offset)
        {
            offset = bounds.Left;
        }
        else if (bounds.Right > offset + areaWidth)
        {
            offset = bounds.Right - areaWidth;
        }

        return ClampOffset(widths, areaWidth, offset);
    }

    public static int ClampOffset(IReadOnlyList<int> widths, int areaWidth, int offset) =>
        Math.Clamp(offset, 0, Math.Max(0, GetTotalWidth(widths) - areaWidth));

    /// <summary>
    /// Mesto na koje kartica <paramref name="dragIndex"/> ide kad se pusti na <paramref name="x"/> (u traci, uz pomak):
    /// broj ostalih kartica čija je sredina levo od tačke. To je indeks posle premeštanja (0 do broja kartica − 1).
    /// </summary>
    public static int DropIndexAt(IReadOnlyList<int> widths, int offset, int x, int dragIndex)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var bounds = GetTabBounds(widths, 0);
        var content = x + offset;
        var index = 0;
        for (var i = 0; i < bounds.Count; i++)
        {
            if (i != dragIndex && bounds[i].Left + (bounds[i].Width / 2) < content)
            {
                index++;
            }
        }

        return index;
    }

    /// <summary>Vodoravni položaj (u traci, uz pomak) linije koja pokazuje gde će kartica pasti.</summary>
    public static int GetDropMarkerX(IReadOnlyList<int> widths, int offset, int dragIndex, int dropIndex)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var others = GetTabBounds(widths, 0).Where((_, i) => i != dragIndex).ToList();
        if (others.Count == 0)
        {
            return -offset;
        }

        var x = dropIndex <= 0 ? others[0].Left : others[Math.Min(dropIndex, others.Count) - 1].Right;
        return x - offset;
    }

    /// <summary>Kartica na tački <paramref name="x"/> (u traci, uz pomak) ili -1; samo unutar prostora za kartice.</summary>
    public static int TabAt(IReadOnlyList<int> widths, int areaWidth, int offset, int x)
    {
        ArgumentNullException.ThrowIfNull(widths);

        if (x < 0 || x >= areaWidth)
        {
            return -1;
        }

        var bounds = GetTabBounds(widths, 0);
        var content = x + offset;
        for (var i = 0; i < bounds.Count; i++)
        {
            if (content >= bounds[i].Left && content < bounds[i].Right)
            {
                return i;
            }
        }

        return -1;
    }
}
