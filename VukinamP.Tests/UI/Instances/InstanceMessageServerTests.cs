using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VukinamP.UI.Instances;

namespace VukinamP.Tests.UI.Instances;

/// <summary>Prijem poruka drugih instanci: pravi named pipe, spajanje zahteva i čekanje na obrađivač.</summary>
public sealed class InstanceMessageServerTests
{
    private static readonly TimeSpan ShortBatch = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void Send_HandlerReceivesSources()
    {
        var pipeName = UniquePipeName();
        var received = new BlockingCollection<IReadOnlyList<string>>();
        using var server = new InstanceMessageServer(pipeName, NullLogger.Instance, batchWindow: ShortBatch);
        server.SetHandler(received.Add, context: null);
        server.Start();

        Assert.True(InstanceMessageClient.TrySend(pipeName, [@"C:\Muzika\Ćao.mp3", "https://youtu.be/dQw4w9WgXcQ"], SendTimeout));

        Assert.True(received.TryTake(out var sources, WaitTimeout));
        Assert.Equal([@"C:\Muzika\Ćao.mp3", "https://youtu.be/dQw4w9WgXcQ"], sources);
    }

    [Fact]
    public void SendWithoutSources_DeliversEmptyRequest()
    {
        var pipeName = UniquePipeName();
        var received = new BlockingCollection<IReadOnlyList<string>>();
        using var server = new InstanceMessageServer(pipeName, NullLogger.Instance, batchWindow: ShortBatch);
        server.SetHandler(received.Add, context: null);
        server.Start();

        Assert.True(InstanceMessageClient.TrySend(pipeName, [], SendTimeout));

        Assert.True(received.TryTake(out var sources, WaitTimeout));
        Assert.Empty(sources);
    }

    [Fact]
    public void RequestsInQuickSuccession_MergedIntoOne()
    {
        var pipeName = UniquePipeName();
        var received = new BlockingCollection<IReadOnlyList<string>>();
        using var server = new InstanceMessageServer(pipeName, NullLogger.Instance, batchWindow: TimeSpan.FromSeconds(1));
        server.SetHandler(received.Add, context: null);
        server.Start();

        // Kao Explorer koji za tri izabrana fajla pokrene tri procesa.
        Assert.True(InstanceMessageClient.TrySend(pipeName, [@"C:\a.mp3"], SendTimeout));
        Assert.True(InstanceMessageClient.TrySend(pipeName, [@"C:\b.mp3"], SendTimeout));
        Assert.True(InstanceMessageClient.TrySend(pipeName, [@"C:\c.mp3"], SendTimeout));

        Assert.True(received.TryTake(out var sources, WaitTimeout));
        Assert.Equal([@"C:\a.mp3", @"C:\b.mp3", @"C:\c.mp3"], sources);
        Assert.False(received.TryTake(out _, TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public void InvalidMessage_Ignored_NextMessageReceived()
    {
        var pipeName = UniquePipeName();
        var received = new BlockingCollection<IReadOnlyList<string>>();
        using var server = new InstanceMessageServer(pipeName, NullLogger.Instance, batchWindow: ShortBatch);
        server.SetHandler(received.Add, context: null);
        server.Start();

        using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly))
        {
            pipe.Connect(SendTimeout);
            pipe.Write(Encoding.UTF8.GetBytes("nešto drugo\nC:\\x.mp3"));
        }

        Assert.True(InstanceMessageClient.TrySend(pipeName, [@"C:\a.mp3"], SendTimeout));

        Assert.True(received.TryTake(out var sources, WaitTimeout));
        Assert.Equal([@"C:\a.mp3"], sources);
    }

    [Fact]
    public void NoServer_SendFails()
    {
        Assert.False(InstanceMessageClient.TrySend(UniquePipeName(), [@"C:\a.mp3"], TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void AfterDispose_SendFails()
    {
        var pipeName = UniquePipeName();
        var server = new InstanceMessageServer(pipeName, NullLogger.Instance, batchWindow: ShortBatch);
        server.Start();
        server.Dispose();

        Assert.False(InstanceMessageClient.TrySend(pipeName, [@"C:\a.mp3"], TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void RequestBeforeHandler_DeliveredWhenHandlerSet()
    {
        var time = new FakeTimeProvider();
        using var server = new InstanceMessageServer(UniquePipeName(), NullLogger.Instance, time);
        var received = new List<IReadOnlyList<string>>();

        server.Enqueue([@"C:\a.mp3"]);
        time.Advance(InstanceMessageServer.BatchWindow);
        Assert.Empty(received);

        server.SetHandler(received.Add, context: null);

        Assert.Equal([@"C:\a.mp3"], Assert.Single(received));
    }

    [Fact]
    public void Batch_WaitsForWindowAfterLastRequest()
    {
        var time = new FakeTimeProvider();
        using var server = new InstanceMessageServer(UniquePipeName(), NullLogger.Instance, time);
        var received = new List<IReadOnlyList<string>>();
        server.SetHandler(received.Add, context: null);

        server.Enqueue([@"C:\a.mp3"]);
        time.Advance(InstanceMessageServer.BatchWindow / 2);
        server.Enqueue([@"C:\b.mp3"]);
        time.Advance(InstanceMessageServer.BatchWindow / 2);
        Assert.Empty(received);

        time.Advance(InstanceMessageServer.BatchWindow / 2);
        Assert.Equal([@"C:\a.mp3", @"C:\b.mp3"], Assert.Single(received));
    }

    [Fact]
    public void Batch_LimitedToMaxDuration()
    {
        var time = new FakeTimeProvider();
        using var server = new InstanceMessageServer(UniquePipeName(), NullLogger.Instance, time);
        var received = new List<IReadOnlyList<string>>();
        server.SetHandler(received.Add, context: null);

        // Zahtevi stižu neprestano, ali se prvi spoj predaje najkasnije posle najdužeg spajanja.
        var step = InstanceMessageServer.BatchWindow / 3;
        var elapsed = TimeSpan.Zero;
        while (received.Count == 0 && elapsed <= InstanceMessageServer.MaxBatchDuration)
        {
            server.Enqueue([$@"C:\{elapsed.TotalMilliseconds}.mp3"]);
            time.Advance(step);
            elapsed += step;
        }

        Assert.Single(received);
        Assert.True(elapsed <= InstanceMessageServer.MaxBatchDuration + step);
    }

    [Fact]
    public void Handler_PostedThroughContext()
    {
        var time = new FakeTimeProvider();
        using var server = new InstanceMessageServer(UniquePipeName(), NullLogger.Instance, time);
        var context = new RecordingContext();
        var received = new List<IReadOnlyList<string>>();
        server.SetHandler(received.Add, context);

        server.Enqueue([@"C:\a.mp3"]);
        time.Advance(InstanceMessageServer.BatchWindow);
        Assert.Empty(received);

        context.RunAll();
        Assert.Single(received);
    }

    [Fact]
    public void AfterDispose_NothingDelivered()
    {
        var time = new FakeTimeProvider();
        var server = new InstanceMessageServer(UniquePipeName(), NullLogger.Instance, time);
        var received = new List<IReadOnlyList<string>>();
        server.SetHandler(received.Add, context: null);

        server.Enqueue([@"C:\a.mp3"]);
        server.Dispose();
        time.Advance(InstanceMessageServer.BatchWindow);
        server.Enqueue([@"C:\b.mp3"]);
        time.Advance(InstanceMessageServer.BatchWindow);

        Assert.Empty(received);
    }

    internal static string UniquePipeName() => "VukinamP-test-" + Guid.NewGuid().ToString("N");

    private sealed class RecordingContext : SynchronizationContext
    {
        private readonly List<(SendOrPostCallback Callback, object? State)> _posted = [];

        public override void Post(SendOrPostCallback d, object? state) => _posted.Add((d, state));

        public void RunAll()
        {
            foreach (var (callback, state) in _posted)
            {
                callback(state);
            }

            _posted.Clear();
        }
    }
}
