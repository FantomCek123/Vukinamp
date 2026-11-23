using NAudio.Wave;
using VukinamP.Audio.Formats;
using VukinamP.Audio.Visualization;

namespace VukinamP.Tests.Audio;

public sealed class VisualizationTapTests
{
    [Fact]
    public void Read_PassesSoundUnchanged()
    {
        var tap = new VisualizationTap(new CountingProvider(), minimumCapacity: 64);
        var buffer = new float[20];

        var read = tap.Read(buffer, 0, buffer.Length);

        Assert.Equal(20, read);
        Assert.Equal(Enumerable.Range(0, 20).Select(i => (float)i), buffer);
        Assert.Equal(10, tap.WrittenFrames);
    }

    [Fact]
    public void CopyLatest_GivesMonoOfLatestFramesBeforeDelay()
    {
        var tap = new VisualizationTap(new CountingProvider(), minimumCapacity: 64);
        tap.Read(new float[20], 0, 20);

        var latest = new float[3];
        tap.CopyLatest(latest, delayFrames: 2);

        // Okvir n je (2n, 2n + 1), mono 2n + 0,5; poslednji okviri su 0–9, kašnjenje 2 ostavlja 5, 6 i 7.
        Assert.Equal([10.5f, 12.5f, 14.5f], latest);
    }

    [Fact]
    public void CopyLatest_BeforeEnoughSound_FillsZeros()
    {
        var tap = new VisualizationTap(new CountingProvider(), minimumCapacity: 64);
        tap.Read(new float[4], 0, 4);

        var latest = new float[4];
        tap.CopyLatest(latest, delayFrames: 0);

        Assert.Equal([0f, 0f, 0.5f, 2.5f], latest);
    }

    [Fact]
    public void Ring_WrapsAround()
    {
        var tap = new VisualizationTap(new CountingProvider(), minimumCapacity: 8);
        for (var i = 0; i < 5; i++)
        {
            tap.Read(new float[10], 0, 10);
        }

        var latest = new float[2];
        tap.CopyLatest(latest, delayFrames: 0);

        Assert.Equal(8, tap.Capacity);
        Assert.Equal([(2 * 23) + 0.5f, (2 * 24) + 0.5f], latest);
    }

    [Fact]
    public void CopyLatest_LargerThanBuffer_Throws()
    {
        var tap = new VisualizationTap(new CountingProvider(), minimumCapacity: 8);

        Assert.Throws<ArgumentOutOfRangeException>(() => tap.CopyLatest(new float[6], delayFrames: 4));
    }

    /// <summary>Uzorak i ima vrednost i (levi kanal paran, desni neparan), nastavljajući od prethodnog čitanja.</summary>
    private sealed class CountingProvider : ISampleProvider
    {
        private int _next;

        public WaveFormat WaveFormat { get; } = MixFormat.Create(48_000);

        public int Read(float[] buffer, int offset, int count)
        {
            for (var i = 0; i < count; i++)
            {
                buffer[offset + i] = _next++;
            }

            return count;
        }
    }
}
