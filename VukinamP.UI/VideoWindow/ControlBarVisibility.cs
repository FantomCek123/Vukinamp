namespace VukinamP.UI.VideoWindow;

/// <summary>
/// Kada se na celom ekranu vide traka sa komandama i kursor (čista logika, vreme zadaje pozivalac): pojave se kad se
/// miš pomeri, a nestanu posle <see cref="HideDelay"/> bez pomeranja. Dok je miš iznad trake ili se premotava, traka
/// ostaje (i rok se produžava, pa ne nestane odmah kad miš ode sa nje).
/// </summary>
public sealed class ControlBarVisibility
{
    public static readonly TimeSpan HideDelay = TimeSpan.FromSeconds(3);

    private TimeSpan? _hideAt;

    /// <summary>Miš se pomerio u trenutku <paramref name="now"/>: traka i kursor se pojavljuju.</summary>
    public void NoteMouseMoved(TimeSpan now) => _hideAt = now + HideDelay;

    /// <summary>Sakriva odmah (npr. izlaz sa celog ekrana).</summary>
    public void Hide() => _hideAt = null;

    /// <summary>Da li se traka vidi u trenutku <paramref name="now"/>; <paramref name="isHeld"/>: miš je iznad nje ili se vuče klizač.</summary>
    public bool IsShown(TimeSpan now, bool isHeld)
    {
        if (_hideAt is not { } hideAt)
        {
            return false;
        }

        if (isHeld)
        {
            _hideAt = now + HideDelay;
            return true;
        }

        if (now >= hideAt)
        {
            _hideAt = null;
            return false;
        }

        return true;
    }
}
