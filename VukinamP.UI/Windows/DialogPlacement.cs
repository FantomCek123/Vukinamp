namespace VukinamP.UI.Windows;

/// <summary>Mesto pomoćnog prozora (podešavanja, tranzicija) pri prvom otvaranju.</summary>
public static class DialogPlacement
{
    /// <summary>Gornji levi ugao prozora veličine <paramref name="size"/> centriranog iznad <paramref name="owner"/>-a, unutar radne površine.</summary>
    public static Point CenterOver(Rectangle owner, Size size, Rectangle workingArea)
    {
        var x = owner.Left + ((owner.Width - size.Width) / 2);
        var y = owner.Top + ((owner.Height - size.Height) / 2);
        return new Point(
            Math.Clamp(x, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - size.Width)),
            Math.Clamp(y, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - size.Height)));
    }

    /// <summary>Isto, za prozor <paramref name="owner"/> na njegovom ekranu.</summary>
    public static Point CenterOver(Form owner, Size size)
    {
        ArgumentNullException.ThrowIfNull(owner);

        return CenterOver(owner.Bounds, size, Screen.FromControl(owner).WorkingArea);
    }
}
