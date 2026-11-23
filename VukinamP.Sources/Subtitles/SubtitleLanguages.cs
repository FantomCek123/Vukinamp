namespace VukinamP.Sources.Subtitles;

/// <summary>Jezici titlova koje program nudi i njihovi kodovi kod servisa (ISO 639-2 kako ih koristi OpenSubtitles).</summary>
public static class SubtitleLanguages
{
    // OpenSubtitles srpski vodi pod "scc" (upit sa "srp" ne nalazi ništa); BSPlayer dobija oba.
    public static IReadOnlyList<SubtitleLanguageInfo> All { get; } =
    [
        new(SubtitleLanguage.Serbian, "Serbian", ["scc", "srp"], "sr"),
        new(SubtitleLanguage.Croatian, "Croatian", ["hrv"], "hr"),
        new(SubtitleLanguage.Bosnian, "Bosnian", ["bos"], "bs"),
        new(SubtitleLanguage.Slovenian, "Slovenian", ["slv"], "sl"),
        new(SubtitleLanguage.Macedonian, "Macedonian", ["mac"], "mk"),
        new(SubtitleLanguage.English, "English", ["eng"], "en"),
        new(SubtitleLanguage.German, "German", ["ger"], "de"),
        new(SubtitleLanguage.French, "French", ["fre"], "fr"),
        new(SubtitleLanguage.Spanish, "Spanish", ["spa"], "es"),
        new(SubtitleLanguage.Italian, "Italian", ["ita"], "it"),
        new(SubtitleLanguage.Portuguese, "Portuguese", ["por"], "pt"),
        new(SubtitleLanguage.BrazilianPortuguese, "Portuguese (Brazil)", ["pob"], "pt-BR"),
        new(SubtitleLanguage.Russian, "Russian", ["rus"], "ru"),
        new(SubtitleLanguage.Hungarian, "Hungarian", ["hun"], "hu"),
        new(SubtitleLanguage.Romanian, "Romanian", ["rum"], "ro"),
        new(SubtitleLanguage.Bulgarian, "Bulgarian", ["bul"], "bg"),
        new(SubtitleLanguage.Polish, "Polish", ["pol"], "pl"),
        new(SubtitleLanguage.Czech, "Czech", ["cze"], "cs"),
        new(SubtitleLanguage.Greek, "Greek", ["ell"], "el"),
        new(SubtitleLanguage.Turkish, "Turkish", ["tur"], "tr"),
        new(SubtitleLanguage.Dutch, "Dutch", ["dut"], "nl"),
        new(SubtitleLanguage.Albanian, "Albanian", ["alb"], "sq"),
    ];

    /// <summary>Podaci o jeziku; null za <see cref="SubtitleLanguage.None"/>.</summary>
    public static SubtitleLanguageInfo? Get(SubtitleLanguage language) =>
        All.FirstOrDefault(info => info.Language == language);

    /// <summary>Jezik po kodu servisa (bez obzira na velika slova); null za nepoznat kod.</summary>
    public static SubtitleLanguageInfo? FromServiceCode(string? code) =>
        code is null
            ? null
            : All.FirstOrDefault(info => info.ServiceCodes.Any(known => string.Equals(known, code, StringComparison.OrdinalIgnoreCase)));
}
