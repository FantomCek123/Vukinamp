namespace VukinamP.UI.SearchWindow;

/// <summary>
/// Šta plejer radi sa pronađenim fajlovima i folderima (pune putanje; folder daje pesme koje su direktno u njemu).
/// Prvi argument je prozor pretrage, vlasnik eventualne poruke (npr. "nema podržanih fajlova").
/// </summary>
/// <param name="Play">Dodaje u izabranu plejlistu i odmah pušta prvu (Enter, dvoklik, "Play").</param>
/// <param name="AddToPlaylist">Dodaje na kraj izabrane plejliste, bez prekida onoga što svira.</param>
/// <param name="Enqueue">Dodaje na kraj queue-a (Q).</param>
/// <param name="LoadSubtitles">
/// Fajl titlova (Enter, dvoklik) postaje titl videa koji svira; vraća false kad video ne svira (fajl se tada otvara
/// svojim programom, kao ranije).
/// </param>
/// <param name="TogglePause">Space u listi: pauzira pesmu koja svira, a pauziranu nastavlja (kao Space svuda).</param>
public sealed record SearchActions(
    Action<IWin32Window, IReadOnlyList<string>> Play,
    Action<IWin32Window, IReadOnlyList<string>> AddToPlaylist,
    Action<IWin32Window, IReadOnlyList<string>> Enqueue,
    Func<string, bool>? LoadSubtitles = null,
    Action? TogglePause = null);
