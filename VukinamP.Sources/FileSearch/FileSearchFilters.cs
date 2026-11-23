using System.Collections.Frozen;

namespace VukinamP.Sources.FileSearch;

/// <summary>
/// Šta koji filter propušta. Spiskovi ekstenzija su podrazumevani spiskovi programa Everything 1.4 (Audio dopunjen
/// sa <c>opus</c>), pa sopstveni indeks i Everything daju iste rezultate. Filter sa ekstenzijama propušta samo fajlove.
/// </summary>
public static class FileSearchFilters
{
    private const char ExtensionSeparator = ';';
    private const string ExtensionFunction = "ext:";
    private const string FolderFunction = "folder:";

    private const string AudioExtensions =
        "aac;ac3;aif;aifc;aiff;amr;ape;au;cda;dts;fla;flac;it;m1a;m2a;m3u;m4a;m4b;m4p;mid;midi;mka;mod;mp2;mp3;mpa;ogg;opus;ra;rmi;snd;spc;umx;voc;wav;wma;xm";

    private const string CompressedExtensions =
        "7z;ace;arj;bz2;cab;gz;gzip;jar;r00;r01;r02;r03;r04;r05;r06;r07;r08;r09;r10;r11;r12;r13;r14;r15;r16;r17;r18;r19;r20;"
        + "r21;r22;r23;r24;r25;r26;r27;r28;r29;rar;tar;tgz;z;zip";

    private const string DocumentExtensions =
        "c;chm;cpp;csv;cxx;doc;docm;docx;dot;dotm;dotx;h;hpp;htm;html;hxx;ini;java;lua;mht;mhtml;odt;pdf;potx;potm;ppam;"
        + "ppsm;ppsx;pps;ppt;pptm;pptx;rtf;sldm;sldx;thmx;txt;vsd;wpd;wps;wri;xlam;xls;xlsb;xlsm;xlsx;xltm;xltx;xml";

    private const string ExecutableExtensions = "bat;cmd;exe;msi;msp;scr";

    private const string PictureExtensions = "ani;bmp;gif;ico;jpe;jpeg;jpg;pcx;png;psd;tga;tif;tiff;webp;wmf";

    private const string VideoExtensions =
        "3g2;3gp;3gp2;3gpp;amr;amv;asf;avi;bdmv;bik;d2v;divx;drc;dsa;dsm;dss;dsv;evo;f4v;flc;fli;flic;flv;hdmov;ifo;ivf;"
        + "m1v;m2p;m2t;m2ts;m2v;m4b;m4p;m4v;mkv;mp2v;mp4;mp4v;mpe;mpeg;mpg;mpls;mpv2;mpv4;mov;mts;ogm;ogv;pss;pva;qt;ram;"
        + "ratdvd;rm;rmm;rmvb;roq;rpm;smil;smk;swf;tp;tpr;ts;vob;vp6;webm;wm;wmp;wmv";

    private static readonly FrozenDictionary<FileSearchFilter, string> ExtensionLists = new Dictionary<FileSearchFilter, string>
    {
        [FileSearchFilter.Audio] = AudioExtensions,
        [FileSearchFilter.Compressed] = CompressedExtensions,
        [FileSearchFilter.Document] = DocumentExtensions,
        [FileSearchFilter.Executable] = ExecutableExtensions,
        [FileSearchFilter.Picture] = PictureExtensions,
        [FileSearchFilter.Video] = VideoExtensions,
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<FileSearchFilter, FrozenSet<string>> ExtensionSets =
        ExtensionLists.ToFrozenDictionary(pair => pair.Key, pair => ParseExtensions(pair.Value));

    /// <summary>Svi filteri, redom kao u meniju.</summary>
    public static IReadOnlyList<FileSearchFilter> All { get; } =
    [
        FileSearchFilter.Everything,
        FileSearchFilter.Audio,
        FileSearchFilter.Compressed,
        FileSearchFilter.Document,
        FileSearchFilter.Executable,
        FileSearchFilter.Folder,
        FileSearchFilter.Picture,
        FileSearchFilter.Video,
    ];

    /// <summary>Naziv u meniju i u statusnoj traci.</summary>
    public static string GetDisplayName(FileSearchFilter filter) => filter switch
    {
        FileSearchFilter.Everything => "Everything",
        FileSearchFilter.Audio => "Audio",
        FileSearchFilter.Compressed => "Compressed",
        FileSearchFilter.Document => "Document",
        FileSearchFilter.Executable => "Executable",
        FileSearchFilter.Folder => "Folder",
        FileSearchFilter.Picture => "Picture",
        FileSearchFilter.Video => "Video",
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "Nepoznat filter."),
    };

    /// <summary>
    /// Ekstenzije koje filter propušta (malim slovima, bez tačke; poređenje ne razlikuje velika i mala slova), ili
    /// null kad filter ne gleda ekstenziju (<see cref="FileSearchFilter.Everything"/>, <see cref="FileSearchFilter.Folder"/>).
    /// </summary>
    public static FrozenSet<string>? GetExtensions(FileSearchFilter filter) =>
        ExtensionSets.TryGetValue(filter, out var set) ? set : null;

    /// <summary>Isti filter u sintaksi programa Everything (<c>ext:mp3;flac…</c>, <c>folder:</c>); prazno za sve fajlove.</summary>
    public static string ToEverythingSearch(FileSearchFilter filter) => filter switch
    {
        FileSearchFilter.Everything => string.Empty,
        FileSearchFilter.Folder => FolderFunction,
        _ when ExtensionLists.TryGetValue(filter, out var list) => ExtensionFunction + list,
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "Nepoznat filter."),
    };

    /// <summary>Spisak ekstenzija odvojenih tačka-zarezom (<c>mp3;.FLAC</c>) u skup; prazni delovi se preskaču.</summary>
    public static FrozenSet<string> ParseExtensions(string list)
    {
        ArgumentNullException.ThrowIfNull(list);

        return list
            .Split(ExtensionSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(extension => extension.TrimStart('.').ToLowerInvariant())
            .Where(extension => extension.Length > 0)
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }
}
