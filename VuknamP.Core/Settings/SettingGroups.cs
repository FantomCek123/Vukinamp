namespace VuknamP.Core.Settings;

/// <summary>
/// Poznate grupe podešavanja, po redosledu u dijalogu. Svaka funkcija stavlja svoja podešavanja u neku od njih,
/// a nova grupa se dodaje ovde.
/// </summary>
public static class SettingGroups
{
    private const int Step = 10;

    public static SettingGroup Transition { get; } = new("transition", "Tranzicija", Step * 1);

    public static SettingGroup Sound { get; } = new("sound", "Zvuk", Step * 2);

    public static SettingGroup RepeatAndErrors { get; } = new("repeatAndErrors", "Ponavljanje i greške", Step * 3);

    public static SettingGroup YouTube { get; } = new("youtube", "YouTube", Step * 4);

    public static SettingGroup Player { get; } = new("player", "Plejer", Step * 5);

    public static SettingGroup Windows { get; } = new("windows", "Windows", Step * 6);

    public static SettingGroup Other { get; } = new("other", "Ostalo", Step * 7);
}
