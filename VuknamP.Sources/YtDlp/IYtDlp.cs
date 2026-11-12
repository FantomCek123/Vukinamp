namespace VuknamP.Sources.YtDlp;

/// <summary>Pokretanje yt-dlp-a (<see cref="YtDlpRunner"/>); iza interfejsa zbog testova uvoza i keša.</summary>
public interface IYtDlp
{
    /// <summary>
    /// Pokreće yt-dlp i vraća standardni izlaz. Neuspeh je <see cref="YtDlpException"/> sa vrstom greške, prekid
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<string> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default);
}
