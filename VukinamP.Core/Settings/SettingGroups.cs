namespace VukinamP.Core.Settings;

/// <summary>
/// Poznate grupe podešavanja, po redosledu u dijalogu. Svaka funkcija stavlja svoja podešavanja u neku od njih,
/// a nova grupa se dodaje ovde.
/// </summary>
public static class SettingGroups
{
    private const int Step = 10;

    public static SettingGroup Transition { get; } = new("transition", "Transition", Step * 1);

    public static SettingGroup Sound { get; } = new("sound", "Sound", Step * 2);

    public static SettingGroup RepeatAndErrors { get; } = new("repeatAndErrors", "Repeat and errors", Step * 3);

    public static SettingGroup YouTube { get; } = new("youtube", "YouTube", Step * 4);

    /// <summary>Pretraga fajlova na računaru (prozor "Search", korak 31); između YouTube-a i plejera.</summary>
    public static SettingGroup Search { get; } = new("search", "Search", (Step * 4) + (Step / 2));

    public static SettingGroup Player { get; } = new("player", "Player", Step * 5);

    /// <summary>Slika iz video fajlova (prozor "Video", koraci 33–34); između plejera i Windowsa.</summary>
    public static SettingGroup Video { get; } = new("video", "Video", (Step * 5) + (Step / 2));

    /// <summary>Titlovi u prozoru "Video" (zahtev korisnika posle koraka 34); između videa i Windowsa.</summary>
    public static SettingGroup Subtitles { get; } = new("subtitles", "Subtitles", (Step * 5) + (Step * 3 / 4));

    /// <summary>Displej spektra i osciloskopa u glavnom prozoru (zahtev korisnika); između titlova i Windowsa.</summary>
    public static SettingGroup Visualization { get; } = new("visualization", "Visualization", (Step * 5) + (Step * 7 / 8));

    public static SettingGroup Windows { get; } = new("windows", "Windows", Step * 6);

    public static SettingGroup Other { get; } = new("other", "Other", Step * 7);
}
