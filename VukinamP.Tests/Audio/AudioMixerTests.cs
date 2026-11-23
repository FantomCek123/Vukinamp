using VukinamP.Audio.Mixing;

namespace VukinamP.Tests.Audio;

public sealed class AudioMixerTests
{
    private const int SampleRate = 48_000;
    private const int BlockFrames = 480;
    private const int BlockSamples = BlockFrames * 2;
    private const int AllocationIterations = 100;

    [Fact]
    public void Read_WithoutInputs_ReturnsFullBlockOfSilence()
    {
        var mixer = new AudioMixer(SampleRate);
        var buffer = Enumerable.Repeat(1f, BlockSamples).ToArray();

        Assert.Equal(BlockSamples, mixer.Read(buffer, 0, BlockSamples));
        Assert.All(buffer, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void Read_SumsAllInputs()
    {
        var mixer = new AudioMixer(SampleRate);
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.25f)));
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.5f)));

        var output = Read(mixer, BlockSamples);

        Assert.All(output, sample => Assert.Equal(0.75f, sample));
    }

    [Fact]
    public void Read_BlockLargerThanScratch_MixesWholeBlock()
    {
        const int Samples = 20_000;
        var mixer = new AudioMixer(SampleRate);
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.25f)));
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.5f)));

        var output = Read(mixer, Samples);

        Assert.All(output, sample => Assert.Equal(0.75f, sample));
    }

    [Fact]
    public void Read_InputEnds_IsMarkedFinishedAndNoLongerRead()
    {
        var mixer = new AudioMixer(SampleRate);
        var source = new ConstantSampleProvider(0.5f, frames: 100);
        var input = new MixerInput(source);
        mixer.Add(input);

        var output = Read(mixer, BlockSamples);

        Assert.Equal(0.5f, output[199]);
        Assert.Equal(0f, output[200]);
        Assert.True(input.IsFinished);
        Assert.False(input.IsRetiring);

        var reads = source.ReadCount;
        Read(mixer, BlockSamples);
        Assert.Equal(reads, source.ReadCount);
    }

    [Fact]
    public void FadeOutAndFinish_FinishesAfterFade()
    {
        var mixer = new AudioMixer(SampleRate);
        var input = new MixerInput(new ConstantSampleProvider(0.5f));
        mixer.Add(input);

        input.FadeOutAndFinish(BlockFrames);
        var fading = Read(mixer, BlockSamples);

        Assert.True(input.IsRetiring);
        Assert.False(input.IsFinished);
        Assert.Equal(0f, fading[^1]);

        var after = Read(mixer, BlockSamples);
        Assert.True(input.IsFinished);
        Assert.All(after, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void InitialGainZero_FadesIn()
    {
        var mixer = new AudioMixer(SampleRate);
        var input = new MixerInput(new ConstantSampleProvider(0.5f), initialGain: 0f);
        mixer.Add(input);
        input.Fade.FadeTo(1f, BlockFrames);

        var output = Read(mixer, BlockSamples);

        Assert.True(output[0] < 0.01f);
        Assert.Equal(0.5f, output[^1]);
    }

    [Fact]
    public void Add_SameInputTwice_AddsOnce()
    {
        var mixer = new AudioMixer(SampleRate);
        var input = new MixerInput(new ConstantSampleProvider(0.25f));

        mixer.Add(input);
        mixer.Add(input);

        Assert.Single(mixer.Inputs);
        Assert.All(Read(mixer, BlockSamples), sample => Assert.Equal(0.25f, sample));
    }

    [Fact]
    public void Remove_RemovesOnlyThatInput()
    {
        var mixer = new AudioMixer(SampleRate);
        var first = new MixerInput(new ConstantSampleProvider(0.25f));
        var second = new MixerInput(new ConstantSampleProvider(0.5f));
        mixer.Add(first);
        mixer.Add(second);

        Assert.True(mixer.Remove(first));
        Assert.False(mixer.Remove(first));
        Assert.Equal([second], mixer.Inputs);
        Assert.All(Read(mixer, BlockSamples), sample => Assert.Equal(0.5f, sample));
    }

    [Fact]
    public void Add_OtherFormat_Throws()
    {
        var mixer = new AudioMixer(SampleRate);
        var input = new MixerInput(new ConstantSampleProvider(0.5f, sampleRate: 44_100));

        Assert.Throws<ArgumentException>(() => mixer.Add(input));
    }

    [Fact]
    public async Task AddAndRemoveWhileReading_NeverBreaksReading()
    {
        var mixer = new AudioMixer(SampleRate);
        using var stop = new CancellationTokenSource();

        var changer = Task.Run(() =>
        {
            var inputs = Enumerable.Range(0, 3).Select(_ => new MixerInput(new ConstantSampleProvider(0.1f))).ToArray();
            var round = 0;
            while (!stop.IsCancellationRequested)
            {
                var input = inputs[round++ % inputs.Length];
                mixer.Add(input);
                mixer.Remove(input);
            }
        });

        var buffer = new float[BlockSamples];
        for (var i = 0; i < 20_000; i++)
        {
            Assert.Equal(BlockSamples, mixer.Read(buffer, 0, BlockSamples));
            Assert.All(buffer, sample => Assert.InRange(sample, 0f, 0.31f));
        }

        await stop.CancelAsync();
        await changer;
    }

    [Fact]
    public void Read_WithThreeInputs_DoesNotAllocate()
    {
        var mixer = new AudioMixer(SampleRate);
        var fading = new MixerInput(new ConstantSampleProvider(0.25f));
        mixer.Add(fading);
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.25f)));
        mixer.Add(new MixerInput(new ConstantSampleProvider(0.25f), initialGain: 0f));
        var buffer = new float[BlockSamples];

        var allocated = Allocations.Measure(
            i =>
            {
                fading.Fade.FadeTo(i % 2 == 0 ? 0f : 1f, BlockFrames / 2);
                mixer.Read(buffer, 0, BlockSamples);
            },
            AllocationIterations,
            AllocationIterations);

        Assert.Equal(0, allocated);
    }

    private static float[] Read(AudioMixer mixer, int samples)
    {
        var buffer = new float[samples];
        Assert.Equal(samples, mixer.Read(buffer, 0, samples));
        return buffer;
    }
}
