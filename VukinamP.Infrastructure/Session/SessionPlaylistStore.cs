using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VukinamP.Core.Playlists;
using VukinamP.Infrastructure.Files;
using VukinamP.Infrastructure.Playlists.M3u;
using VukinamP.Playback.Playlists;
using VukinamP.Playback.Session;

namespace VukinamP.Infrastructure.Session;

/// <summary>
/// M3U fajlovi otvorenih plejlisti: u njima su pesme plejlisti između pokretanja, a sesija pamti koji fajl pripada kojoj
/// plejlisti (<see cref="SessionPlaylist"/>). Plejlista bez fajla dobija svoj u <see cref="DirectoryPath"/>, sa imenom po Id-ju.
/// </summary>
/// <remarks>
/// <para>
/// Store pamti šta je na disku (koja instanca plejliste je upisana u koji fajl). Plejlista je nepromenljiva, pa se
/// upisuje samo kad se njena instanca promeni; tako periodično čuvanje ne prepisuje velike plejliste bez potrebe.
/// </para>
/// <para>
/// Briše se samo fajl plejliste koja je uklonjena iz programa, i samo ako je u <see cref="DirectoryPath"/>: korisnikovi
/// M3U fajlovi se nikad ne diraju. Fajl koji ne može da se pročita pri učitavanju se ne briše, pa pesme ostaju na disku.
/// </para>
/// <para>Pozivi se ne smeju preklapati; <see cref="SessionSnapshotStore"/> ih izvršava jedan po jedan.</para>
/// </remarks>
public sealed partial class SessionPlaylistStore
{
    /// <summary>Ekstenzija fajlova koje store pravi (UTF-8).</summary>
    public const string FileExtension = M3uFormat.Utf8Extension;

    /// <summary>Ime plejliste čiji fajl nema #PLAYLIST (ime fajla je Id, pa nije za prikaz).</summary>
    public const string FallbackPlaylistName = "Playlist";

    private readonly M3uReader _reader;
    private readonly M3uWriter _writer;
    private readonly ILogger _logger;
    private readonly Dictionary<PlaylistId, SavedPlaylist> _saved = [];

    /// <param name="directoryPath">Puna putanja foldera za fajlove plejlisti (dobija se od <c>IAppPaths</c>).</param>
    /// <param name="codecs">Codec-i za redove M3U fajla (<see cref="M3uLocationCodecs.CreateDefault"/>).</param>
    /// <param name="logger">Log za neuspele upise i brisanja.</param>
    public SessionPlaylistStore(
        string directoryPath,
        IEnumerable<IM3uLocationCodec> codecs,
        ILogger<SessionPlaylistStore>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        ArgumentNullException.ThrowIfNull(codecs);
        if (!Path.IsPathFullyQualified(directoryPath))
        {
            throw new ArgumentException($"Putanja '{directoryPath}' nije puna.", nameof(directoryPath));
        }

        var codecList = codecs.ToArray();
        DirectoryPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directoryPath));
        _reader = new M3uReader(codecList);
        _writer = new M3uWriter(codecList);
        _logger = logger ?? NullLogger<SessionPlaylistStore>.Instance;
    }

    /// <summary>Folder u kom store pravi fajlove plejlisti.</summary>
    public string DirectoryPath { get; }

    /// <summary>Fajl koji dobija plejlista koja ga još nema.</summary>
    public string GetDefaultPath(PlaylistId id)
    {
        if (id.IsEmpty)
        {
            throw new ArgumentException("PlaylistId ne može biti prazan.", nameof(id));
        }

        return Path.Combine(DirectoryPath, id + FileExtension);
    }

    /// <summary>Da li je fajl u folderu store-a (samo takav sme da se obriše).</summary>
    public bool IsManaged(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        return directory is not null &&
               string.Equals(Path.TrimEndingDirectorySeparator(directory), DirectoryPath, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Učitava plejliste iz fajlova sesije, istim redom. Fajl koji ne postoji ili ne može da se pročita: rezervna kopija
    /// (prethodni upis), a ako ni nje nema, plejlista se izostavlja. Ne baca izuzetak zbog fajlova.
    /// </summary>
    public async Task<SessionPlaylistLoadResult> LoadAsync(
        IReadOnlyList<SessionPlaylist> files,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        _saved.Clear();

        var playlists = new List<Playlist>();
        var loaded = new List<SessionPlaylist>();
        var issues = new List<string>();
        var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sessionFile in files)
        {
            ArgumentNullException.ThrowIfNull(sessionFile);
            var file = FindMovedFile(sessionFile, issues);

            if (!usedPaths.Add(Path.GetFullPath(file.FilePath)))
            {
                issues.Add($"Fajl plejliste '{file.FilePath}' je već upotrebljen za drugu plejlistu; plejlista {file.Id} je preskočena.");
                continue;
            }

            var playlist = await TryReadAsync(file, issues, cancellationToken).ConfigureAwait(false);
            if (playlist is not null)
            {
                playlists.Add(playlist);
                loaded.Add(file);
            }
        }

        return new SessionPlaylistLoadResult(new PlaylistSet(playlists), [.. loaded], issues);
    }

    /// <summary>
    /// Upisuje plejliste koje su se promenile od poslednjeg upisa i vraća fajlove svih plejlisti skupa, istim redom.
    /// Fajl plejliste: onaj u koji je store već pisao, pa onaj iz sesije (<paramref name="knownFiles"/>), pa nov u
    /// <see cref="DirectoryPath"/>. Greška diska se prosleđuje; plejliste upisane pre nje ostaju zapamćene kao upisane.
    /// </summary>
    public async Task<ImmutableArray<SessionPlaylist>> WriteAsync(
        PlaylistSet playlists,
        IReadOnlyList<SessionPlaylist> knownFiles,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(knownFiles);

        var known = new Dictionary<PlaylistId, string>();
        foreach (var file in knownFiles)
        {
            known.TryAdd(file.Id, file.FilePath);
        }

        var files = ImmutableArray.CreateBuilder<SessionPlaylist>(playlists.Count);
        foreach (var playlist in playlists.Playlists)
        {
            var path = _saved.TryGetValue(playlist.Id, out var saved)
                ? saved.FilePath
                : known.GetValueOrDefault(playlist.Id) ?? GetDefaultPath(playlist.Id);

            if (saved is null || !ReferenceEquals(saved.Playlist, playlist))
            {
                await WritePlaylistAsync(playlist, path, cancellationToken).ConfigureAwait(false);
                _saved[playlist.Id] = new SavedPlaylist(playlist, path);
            }

            files.Add(new SessionPlaylist(playlist.Id, path));
        }

        return files.MoveToImmutable();
    }

    /// <summary>
    /// Briše fajlove plejlisti koje više nisu u skupu (uklonjene u programu), samo iz <see cref="DirectoryPath"/>.
    /// Zove se posle upisa stanja sesije, da pad između dva koraka ne ostavi sesiju koja pokazuje na obrisan fajl.
    /// Neuspelo brisanje ide u log.
    /// </summary>
    public void DeleteRemoved(PlaylistSet playlists)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        foreach (var (id, saved) in _saved.Where(entry => !playlists.Contains(entry.Key)).ToArray())
        {
            _saved.Remove(id);
            if (IsManaged(saved.FilePath))
            {
                TryDelete(saved.FilePath);
                TryDelete(saved.FilePath + AtomicFileWriter.BackupSuffix);
            }
        }
    }

    // Fajl plejliste koga nema na putanji iz sesije, a fajl istog imena postoji u folderu plejlisti programa: folder
    // podataka je premešten (npr. preimenovanje %LOCALAPPDATA%\VuknamP u VukinamP), a sesija pamti pune putanje.
    // Prvo čuvanje upisuje sesiju sa novom putanjom.
    private SessionPlaylist FindMovedFile(SessionPlaylist file, List<string> issues)
    {
        if (Exists(file.FilePath) || IsManaged(file.FilePath))
        {
            return file;
        }

        string candidate;
        try
        {
            candidate = Path.Combine(DirectoryPath, Path.GetFileName(file.FilePath));
        }
        catch (ArgumentException)
        {
            return file;
        }

        if (!Exists(candidate))
        {
            return file;
        }

        issues.Add($"Fajl plejliste '{file.FilePath}' ne postoji; čita se '{candidate}' iz foldera plejlisti programa.");
        return new SessionPlaylist(file.Id, candidate);

        static bool Exists(string path) => File.Exists(path) || File.Exists(path + AtomicFileWriter.BackupSuffix);
    }

    private async Task<Playlist?> TryReadAsync(SessionPlaylist file, List<string> issues, CancellationToken cancellationToken)
    {
        var backupPath = file.FilePath + AtomicFileWriter.BackupSuffix;

        if (File.Exists(file.FilePath))
        {
            var playlist = await TryReadFileAsync(file, file.FilePath, issues, cancellationToken).ConfigureAwait(false);
            if (playlist is not null)
            {
                _saved[file.Id] = new SavedPlaylist(playlist, file.FilePath);
                return playlist;
            }
        }
        else if (!File.Exists(backupPath))
        {
            issues.Add($"Fajl plejliste '{file.FilePath}' ne postoji; plejlista {file.Id} je izostavljena.");
            return null;
        }

        if (File.Exists(backupPath))
        {
            var playlist = await TryReadFileAsync(file, backupPath, issues, cancellationToken).ConfigureAwait(false);
            if (playlist is not null)
            {
                issues.Add($"Plejlista '{playlist.Name}' je učitana iz rezervne kopije '{backupPath}'.");

                // Glavni fajl nedostaje ili ne valja: bez instance plejliste prvo čuvanje ga upisuje ponovo.
                _saved[file.Id] = new SavedPlaylist(Playlist: null, file.FilePath);
                return playlist;
            }
        }

        issues.Add($"Plejlista {file.Id} je izostavljena.");
        return null;
    }

    private async Task<Playlist?> TryReadFileAsync(
        SessionPlaylist file,
        string path,
        List<string> issues,
        CancellationToken cancellationToken)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(file.FilePath))
                ?? throw new ArgumentException($"Putanja '{file.FilePath}' nije putanja fajla.");

            M3uReadResult result;
            using (var reader = new StreamReader(path, M3uFormat.WriteEncoding, detectEncodingFromByteOrderMarks: true))
            {
                // Relativne putanje važe u odnosu na folder glavnog fajla, i kad se čita rezervna kopija.
                result = await _reader.ReadAsync(reader, directory, FallbackPlaylistName, cancellationToken).ConfigureAwait(false);
            }

            if (result.SkippedEntries.Count > 0)
            {
                issues.Add($"Plejlista '{result.Name}' ('{path}'): {result.SkippedEntries.Count} neprepoznatih redova je preskočeno.");
            }

            var playlist = new Playlist(file.Id, result.Name, result.Tracks);

            // Sortirana plejlista pamti i redosled kojim su pesme dodate.
            return result.AddedOrder.Count == 0
                ? playlist
                : playlist.WithOriginalOrder(result.AddedOrder.Select(index => result.Tracks[index].Id));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            issues.Add($"Fajl plejliste '{path}' ne može da se pročita: {exception.Message}");
            return null;
        }
    }

    private async Task WritePlaylistAsync(Playlist playlist, string path, CancellationToken cancellationToken)
    {
        string content;
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path))
                ?? throw new ArgumentException($"Putanja '{path}' nije putanja fajla.", nameof(path));
            content = _writer.Format(playlist, directory);
        }
        catch (NotSupportedException exception)
        {
            // Pesma čiju lokaciju nijedan codec ne ume da upiše: stari fajl ostaje, a ostatak sesije se čuva.
            LogUnsupportedPlaylist(_logger, playlist.Name, exception);
            return;
        }

        using var file = new AtomicFileWriter(path, _logger);
        await file.WriteAsync(M3uFormat.WriteEncoding.GetBytes(content), cancellationToken).ConfigureAwait(false);
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogDeleteFailed(_logger, path, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Plejlista '{Name}' ne može da se upiše u M3U; fajl nije promenjen.")]
    private static partial void LogUnsupportedPlaylist(ILogger logger, string name, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fajl uklonjene plejliste '{Path}' ne može da se obriše.")]
    private static partial void LogDeleteFailed(ILogger logger, string path, Exception exception);

    /// <summary>Šta je upisano u fajl; <see cref="Playlist"/> je null kad sadržaj fajla treba ponovo upisati.</summary>
    private sealed record SavedPlaylist(Playlist? Playlist, string FilePath);
}
