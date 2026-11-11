using VuknamP.Audio.Buffers;

namespace VuknamP.Tests.Audio;

public sealed class SampleRingBufferTests
{
    private const int Capacity = 10;

    // Float tačno predstavlja cele brojeve do 2^24, pa redni brojevi uzoraka ostaju tačni.
    private const int ConcurrentSampleCount = 2_000_000;
    private const int ConcurrentCapacity = 4_096;
    private const int ConcurrentMaxChunk = 1_500;
    private static readonly TimeSpan ConcurrentTimeout = TimeSpan.FromSeconds(30);

    private const int AllocationIterations = 1_000;

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveCapacity_Throws(int capacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SampleRingBuffer(capacity));

    [Fact]
    public void New_IsEmpty()
    {
        var ring = new SampleRingBuffer(Capacity);

        Assert.Equal(Capacity, ring.Capacity);
        Assert.Equal(0, ring.Count);
        Assert.Equal(Capacity, ring.FreeCount);
        Assert.Equal(0, ring.Read(new float[Capacity]));
    }

    [Fact]
    public void WriteThenRead_ReturnsSamplesInOrder()
    {
        var ring = new SampleRingBuffer(Capacity);

        Assert.Equal(4, ring.Write([1, 2, 3, 4]));
        Assert.Equal(4, ring.Count);
        Assert.Equal(Capacity - 4, ring.FreeCount);

        var destination = new float[4];
        Assert.Equal(4, ring.Read(destination));
        Assert.Equal([1f, 2f, 3f, 4f], destination);
        Assert.Equal(0, ring.Count);
        Assert.Equal(4, ring.TotalWritten);
        Assert.Equal(4, ring.TotalRead);
    }

    [Fact]
    public void Write_MoreThanFree_WritesOnlyFreeSpace()
    {
        var ring = new SampleRingBuffer(Capacity);
        ring.Write(Sequence(0, 7));

        Assert.Equal(3, ring.Write(Sequence(7, 5)));
        Assert.Equal(0, ring.FreeCount);
        Assert.Equal(0, ring.Write([99]));

        var destination = new float[Capacity];
        ring.Read(destination);
        Assert.Equal(Sequence(0, Capacity), destination);
    }

    [Fact]
    public void Read_MoreThanAvailable_ReadsOnlyAvailableAndLeavesRestUntouched()
    {
        var ring = new SampleRingBuffer(Capacity);
        ring.Write([1, 2, 3]);

        var destination = new float[] { -1, -1, -1, -1, -1 };

        Assert.Equal(3, ring.Read(destination));
        Assert.Equal([1f, 2f, 3f, -1f, -1f], destination);
    }

    [Fact]
    public void WriteAndRead_AcrossWrapAround_KeepOrder()
    {
        var ring = new SampleRingBuffer(Capacity);
        var next = 0;
        var expected = 0;

        // Različite veličine pomeraju početak kroz ceo niz, pa se prelaz preko kraja dešava na svakom mestu.
        for (var round = 0; round < 50; round++)
        {
            var writeSize = 1 + (round % 7);
            next += ring.Write(Sequence(next, writeSize));

            var destination = new float[1 + (round % 5)];
            var read = ring.Read(destination);
            for (var i = 0; i < read; i++)
            {
                Assert.Equal(expected++, destination[i]);
            }
        }

        var rest = new float[Capacity];
        var restCount = ring.Read(rest);
        for (var i = 0; i < restCount; i++)
        {
            Assert.Equal(expected++, rest[i]);
        }

        Assert.Equal(next, expected);
    }

    [Fact]
    public async Task ConcurrentProducerAndConsumer_PreserveEverySampleInOrder()
    {
        var ring = new SampleRingBuffer(ConcurrentCapacity);
        using var timeout = new CancellationTokenSource(ConcurrentTimeout);

        var producer = Task.Run(() =>
        {
            var random = new Random(1);
            var chunk = new float[ConcurrentMaxChunk];
            var next = 0;

            while (next < ConcurrentSampleCount)
            {
                timeout.Token.ThrowIfCancellationRequested();
                var size = Math.Min(random.Next(1, ConcurrentMaxChunk), ConcurrentSampleCount - next);
                for (var i = 0; i < size; i++)
                {
                    chunk[i] = next + i;
                }

                var offset = 0;
                while (offset < size)
                {
                    var written = ring.Write(chunk.AsSpan(offset, size - offset));
                    offset += written;
                    if (written == 0)
                    {
                        Thread.Yield();
                    }
                }

                next += size;
            }
        });

        var consumer = Task.Run(() =>
        {
            var random = new Random(2);
            var destination = new float[ConcurrentMaxChunk];
            var expected = 0;

            while (expected < ConcurrentSampleCount)
            {
                timeout.Token.ThrowIfCancellationRequested();
                var read = ring.Read(destination.AsSpan(0, random.Next(1, ConcurrentMaxChunk)));
                if (read == 0)
                {
                    Thread.Yield();
                    continue;
                }

                for (var i = 0; i < read; i++)
                {
                    if (destination[i] != expected)
                    {
                        return expected;
                    }

                    expected++;
                }
            }

            return expected;
        });

        await Task.WhenAll(producer, consumer);

        Assert.Equal(ConcurrentSampleCount, await consumer);
        Assert.Equal(0, ring.Count);
    }

    [Fact]
    public void WriteAndRead_DoNotAllocate()
    {
        var ring = new SampleRingBuffer(Capacity);
        var source = Sequence(0, 7);
        var destination = new float[7];

        // Zagrevanje: prvi poziv prolazi kroz JIT.
        ring.Write(source);
        ring.Read(destination);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < AllocationIterations; i++)
        {
            ring.Write(source);
            ring.Read(destination);
            _ = ring.Count;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private static float[] Sequence(int start, int count) =>
        Enumerable.Range(start, count).Select(value => (float)value).ToArray();
}
