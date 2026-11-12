using VuknamP.Core.Tracks;

namespace VuknamP.Sources.Folders;

/// <summary>Pesme pronađene u putanjama i folderi koji nisu mogli da se pročitaju.</summary>
public sealed record PathImportResult(IReadOnlyList<Track> Tracks, IReadOnlyList<string> UnreadableFolders);
