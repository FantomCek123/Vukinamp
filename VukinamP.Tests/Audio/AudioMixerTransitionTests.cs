using VukinamP.Audio.Mixing;

namespace VukinamP.Tests.Audio;

/// <summary>
/// Ulaz koji čeka prethodnika: gapless i crossfade na tačan okvir, ograničenje na pola pesme, kasno zakazivanje,
/// otkazivanje i rad bez alokacija. Mikser se čita u blokovima od 10 ms, kao audio nit.
/// </summary>
public sealed class AudioMixerTransitionTests
{
    private const int Rate = 48_000;
    private const int BlockFrames = 480;
    private const int BlockSamples = BlockFrames * 2;
    private const float First = 0.5f;
    private const float Second = 0.25f;
    private const double Tolerance = 1e-6;
    private const long LongFrames = 1_000_000;

    [Fact]
    public void Gapless_SuccessorStartsOnFrameAfterPredecessorsLast()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 700));
        var second = MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first);
        mixer.Add(first);
        mixer.Add(second);

        var output = ReadFrames(mixer, BlockFrames * 3);

        for (var frame = 0; frame < BlockFrames * 3; frame++)
        {
            var expected = frame < 700 ? First : Second;
            Assert.Equal(expected, output[frame * 2]);
            Assert.Equal(expected, output[(frame * 2) + 1]);
        }

        Assert.True(first.HasEndedNaturally);
        Assert.True(second.HasStarted);
        Assert.False(second.IsWaiting);
    }

    [Fact]
    public void Successor_BeforeStart_IsNotRead()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 2_000));
        var source = new FiniteTrackSampleProvider(Second, LongFrames);
        var second = MixerInput.CreateSuccessor(source, first);
        mixer.Add(first);
        mixer.Add(second);

        var output = ReadFrames(mixer, BlockFrames * 2);

        Assert.All(output, sample => Assert.Equal(First, sample));
        Assert.Equal(0, source.ReadCount);
        Assert.True(second.IsWaiting);
        Assert.False(second.HasStarted);
    }

    [Fact]
    public void Crossfade_EqualPowerOverlapEndsOnPredecessorsLastFrame()
    {
        const int Overlap = 960;
        const int FirstFrames = 2_000;
        const int StartFrame = FirstFrames - Overlap;

        var mixer = new AudioMixer(Rate) { CrossfadeFrames = Overlap };
        var first = new MixerInput(new FiniteTrackSampleProvider(First, FirstFrames));
        mixer.Add(first);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));

        var output = ReadFrames(mixer, 3_000);

        for (var frame = 0; frame < StartFrame; frame++)
        {
            Assert.Equal(First, output[frame * 2]);
        }

        for (var step = 1; step <= Overlap; step++)
        {
            var frame = StartFrame + step - 1;
            Assert.Equal(Crossfaded(step, Overlap), output[frame * 2], Tolerance);
            Assert.Equal(Crossfaded(step, Overlap), output[(frame * 2) + 1], Tolerance);
        }

        // Poslednji okvir prethodne pesme je tišina, pa posle njega ostaje samo sledeća punom jačinom.
        Assert.Equal(Second, output[(FirstFrames - 1) * 2], Tolerance);
        for (var frame = FirstFrames; frame < 3_000; frame++)
        {
            Assert.Equal(Second, output[frame * 2]);
        }
    }

    [Fact]
    public void Crossfade_ShortTracks_OverlapIsAtMostHalfOfShorterTrack()
    {
        var mixer = new AudioMixer(Rate) { CrossfadeFrames = 960 };
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 1_000));
        mixer.Add(first);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, frames: 600), first));

        var output = ReadFrames(mixer, BlockFrames * 3);

        // Kraća pesma ima 600 okvira, pa pretapanje traje 300 i počinje 300 pre kraja prve.
        Assert.Equal(First, output[699 * 2]);
        Assert.Equal(Crossfaded(1, 300), output[700 * 2], Tolerance);
        Assert.Equal(Second, output[999 * 2], Tolerance);
        Assert.Equal(Second, output[1_000 * 2]);
    }

    [Fact]
    public void Crossfade_ScheduledLate_StartsAtOnceAndFadesOverRemainder()
    {
        var mixer = new AudioMixer(Rate) { CrossfadeFrames = 960 };
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 2_400));
        mixer.Add(first);
        ReadFrames(mixer, BlockFrames * 4);

        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));
        var output = ReadFrames(mixer, BlockFrames * 2);

        // Ostalo je 480 okvira, manje od crossfade-a: pretapanje kreće odmah i traje do kraja prve.
        Assert.Equal(Crossfaded(1, 480), output[0], Tolerance);
        Assert.Equal(Crossfaded(240, 480), output[239 * 2], Tolerance);
        Assert.Equal(Second, output[479 * 2], Tolerance);
        Assert.Equal(Second, output[480 * 2]);
    }

    [Fact]
    public void CrossfadeChange_AppliesToWaitingSuccessor()
    {
        var mixer = new AudioMixer(Rate) { CrossfadeFrames = 960 };
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 2_000));
        mixer.Add(first);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));

        mixer.CrossfadeFrames = 0;
        var output = ReadFrames(mixer, BlockFrames * 5);

        Assert.Equal(First, output[1_999 * 2]);
        Assert.Equal(Second, output[2_000 * 2]);
    }

    [Fact]
    public void UnknownEnd_SuccessorStartsExactlyWherePredecessorEnded()
    {
        var mixer = new AudioMixer(Rate) { CrossfadeFrames = 960 };
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 700, endKnown: false));
        mixer.Add(first);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));

        var output = ReadFrames(mixer, BlockFrames * 3);

        // Kraj se nije znao unapred, pa nema pretapanja, ali ni pauze.
        Assert.Equal(First, output[699 * 2]);
        Assert.Equal(Second, output[700 * 2]);
    }

    [Fact]
    public void PlainSource_SuccessorStartsWherePredecessorEnded()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new ConstantSampleProvider(First, frames: 700));
        mixer.Add(first);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));

        var output = ReadFrames(mixer, BlockFrames * 3);

        Assert.Equal(First, output[699 * 2]);
        Assert.Equal(Second, output[700 * 2]);
    }

    [Fact]
    public void TryCancelStart_BeforeStart_SuccessorNeverPlays()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 700));
        var source = new FiniteTrackSampleProvider(Second, LongFrames);
        var second = MixerInput.CreateSuccessor(source, first);
        mixer.Add(first);
        mixer.Add(second);

        Assert.True(second.TryCancelStart());
        var output = ReadFrames(mixer, BlockFrames * 3);

        Assert.Equal(0f, output[700 * 2]);
        Assert.Equal(0, source.ReadCount);
        Assert.False(second.HasStarted);
        Assert.False(second.IsWaiting);
        Assert.False(second.IsFinished);
    }

    [Fact]
    public void TryCancelStart_AfterStart_Fails()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 100));
        var second = MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first);
        mixer.Add(first);
        mixer.Add(second);
        ReadFrames(mixer, BlockFrames);

        Assert.False(second.TryCancelStart());
        Assert.True(second.HasStarted);
        Assert.False(new MixerInput(new ConstantSampleProvider(First)).TryCancelStart());
    }

    [Fact]
    public void WithoutPredecessor_StartsAtOnce()
    {
        var mixer = new AudioMixer(Rate);
        mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), predecessor: null));

        var output = ReadFrames(mixer, BlockFrames);

        Assert.All(output, sample => Assert.Equal(Second, sample));
    }

    [Fact]
    public void RetiringPredecessor_DoesNotStartSuccessor()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 2_000));
        var second = MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first);
        mixer.Add(first);
        mixer.Add(second);

        first.FadeOutAndFinish(BlockFrames);
        var output = ReadFrames(mixer, BlockFrames * 6);

        Assert.True(first.IsFinished);
        Assert.True(second.IsWaiting);
        Assert.Equal(0f, output[^1]);
    }

    [Fact]
    public void PredecessorRetiredAfterItsNaturalEnd_SuccessorStillStarts()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new ConstantSampleProvider(First, frames: 700));
        var second = MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first);

        // Zakazana pesma je u nizu pre prethodnika (kao posle seek-a), pa kraj prve vidi tek u sledećem bloku.
        mixer.Add(second);
        mixer.Add(first);
        ReadFrames(mixer, BlockFrames * 2);
        Assert.True(first.HasEndedNaturally);
        Assert.True(second.IsWaiting);

        first.FadeOutAndFinish(BlockFrames);
        var output = ReadFrames(mixer, BlockFrames);

        Assert.True(first.HasEndedNaturally);
        Assert.All(output, sample => Assert.Equal(Second, sample));
    }

    [Fact]
    public void ReplacedPredecessor_SuccessorFollowsNewInput()
    {
        var mixer = new AudioMixer(Rate);
        var first = new MixerInput(new ConstantSampleProvider(First));
        var second = MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first);
        mixer.Add(first);
        mixer.Add(second);
        ReadFrames(mixer, BlockFrames);

        // Kao seek: nov deck prve pesme zamenjuje stari, a zakazana pesma od sada čeka njegov kraj.
        var replacement = new MixerInput(new FiniteTrackSampleProvider(First, frames: 300));
        mixer.Add(replacement);
        second.Predecessor = replacement;
        mixer.Remove(first);
        var output = ReadFrames(mixer, BlockFrames);

        Assert.Equal(First, output[299 * 2]);
        Assert.Equal(Second, output[300 * 2]);
    }

    [Fact]
    public void Transition_DoesNotAllocate()
    {
        var buffer = new float[BlockSamples];
        var least = long.MaxValue;

        // Prvi prolaz zagreva (JIT); ostali mere. Svaki prolaz ima svoj prelaz: početak, pretapanje i kraj prve.
        for (var attempt = 0; attempt < 4 && least > 0; attempt++)
        {
            var mixer = new AudioMixer(Rate) { CrossfadeFrames = 960 };
            var first = new MixerInput(new FiniteTrackSampleProvider(First, frames: 2_000));
            mixer.Add(first);
            mixer.Add(MixerInput.CreateSuccessor(new FiniteTrackSampleProvider(Second, LongFrames), first));

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var block = 0; block < 10; block++)
            {
                mixer.Read(buffer, 0, BlockSamples);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (attempt > 0)
            {
                least = Math.Min(least, allocated);
            }
        }

        Assert.Equal(0, least);
    }

    // Prva pesma po kosinusu, druga po sinusu: zbir snaga je stalan.
    private static double Crossfaded(int step, int frames)
    {
        var angle = Math.PI / 2 * step / frames;
        return (First * Math.Cos(angle)) + (Second * Math.Sin(angle));
    }

    private static float[] ReadFrames(AudioMixer mixer, int frames)
    {
        var output = new float[frames * 2];
        var buffer = new float[BlockSamples];

        for (var done = 0; done < frames; done += BlockFrames)
        {
            var samples = Math.Min(BlockFrames, frames - done) * 2;
            Assert.Equal(samples, mixer.Read(buffer, 0, samples));
            buffer.AsSpan(0, samples).CopyTo(output.AsSpan(done * 2));
        }

        return output;
    }
}
