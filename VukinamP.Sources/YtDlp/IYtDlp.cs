namespace VukinamP.Sources.YtDlp;

/// <summary>Pokretanje yt-dlp-a (<see cref="YtDlpRunner"/>); iza interfejsa zbog testova uvoza i keša.</summary>
public interface IYtDlp
{
    /// <summary>
    /// Pokreće yt-dlp i vraća standardni izlaz. Neuspeh je <see cref="YtDlpException"/> sa vrstom greške, prekid
    /// <see cref="OperationCanceledException"/>. <paramref name="outputLine"/> dobija svaki red izlaza čim stigne
    /// (napredak skidanja).
    /// </summary>
    Task<string> RunAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        Action<string>? outputLine,
        CancellationToken cancellationToken = default);

    /// <summary>Isto, bez praćenja izlaza red po red.</summary>
    Task<string> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default)
        => RunAsync(arguments, timeout, outputLine: null, cancellationToken);
}
