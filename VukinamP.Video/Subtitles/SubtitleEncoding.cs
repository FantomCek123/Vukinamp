namespace VukinamP.Video.Subtitles;

/// <summary>Kodna strana titlova bez oznake na početku (BOM); oznaka uvek ima prednost.</summary>
public enum SubtitleEncoding
{
    /// <summary>Ispravan UTF-8, pa Windows-1251 (ćirilica) ili Windows-1250 (latinica), po slovima.</summary>
    Auto,
    Utf8,
    CentralEuropean,
    Cyrillic,
    Western,
}
