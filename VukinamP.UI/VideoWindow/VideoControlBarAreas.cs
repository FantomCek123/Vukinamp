namespace VukinamP.UI.VideoWindow;

/// <summary>Delovi trake sa komandama na celom ekranu, u pikselima skina (<see cref="VideoControlBarLayout"/>).</summary>
public sealed record VideoControlBarAreas
{
    public required Rectangle Bar { get; init; }

    public required Rectangle PositionBar { get; init; }

    public required Rectangle Previous { get; init; }

    public required Rectangle PlayPause { get; init; }

    public required Rectangle Stop { get; init; }

    public required Rectangle Next { get; init; }

    /// <summary>Proteklo i ukupno vreme.</summary>
    public required Rectangle Time { get; init; }

    /// <summary>Naziv pesme.</summary>
    public required Rectangle Title { get; init; }

    public required Rectangle Volume { get; init; }

    public required Rectangle WindowButton { get; init; }
}
