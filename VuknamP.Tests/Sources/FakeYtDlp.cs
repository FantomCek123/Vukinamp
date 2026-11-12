using System.Collections.Concurrent;
using VuknamP.Sources.YtDlp;

namespace VuknamP.Tests.Sources;

/// <summary>Lažni yt-dlp: beleži pozive, a odgovor daje <see cref="Handler"/>.</summary>
internal sealed class FakeYtDlp : IYtDlp
{
    public ConcurrentQueue<YtDlpCall> Calls { get; } = new();

    public Func<IReadOnlyList<string>, CancellationToken, Task<string>> Handler { get; set; } = (_, _) => Task.FromResult("{}");

    public Task<string> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls.Enqueue(new YtDlpCall([.. arguments], timeout));
        return Handler(arguments, cancellationToken);
    }

    /// <summary>Putanja iz argumenta <c>-o</c> (bez udvojenih '%').</summary>
    public static string OutputPath(IReadOnlyList<string> arguments)
    {
        var index = arguments.ToList().IndexOf("-o");
        return arguments[index + 1].Replace("%%", "%", StringComparison.Ordinal);
    }
}

internal sealed record YtDlpCall(IReadOnlyList<string> Arguments, TimeSpan Timeout);
