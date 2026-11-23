using NAudio.Wave;

namespace VukinamP.Audio.Dsp;

/// <summary>Primenjuje <see cref="FadeEnvelope"/> na izvor (npr. pauza celog izlaza sa kratkim fade-om).</summary>
/// <remarks>
/// Uz <c>holdSourceWhenSilent</c>, dok je potpuno utišan ne čita izvor nego daje tišinu: posle fade-a za pauzu
/// pesme stoje tačno tamo gde su utihnule, a ne nastavljaju "nečujno" do trenutka kad se izlaz zaista pauzira.
/// </remarks>
public sealed class FaderSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly bool _holdSourceWhenSilent;

    public FaderSampleProvider(ISampleProvider source, float initialGain = 1f, bool holdSourceWhenSilent = false)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _holdSourceWhenSilent = holdSourceWhenSilent;
        Envelope = new FadeEnvelope(initialGain);
    }

    public WaveFormat WaveFormat => _source.WaveFormat;

    public FadeEnvelope Envelope { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        if (_holdSourceWhenSilent && Envelope.IsSilentNow())
        {
            buffer.AsSpan(offset, count).Clear();
            return count;
        }

        var read = _source.Read(buffer, offset, count);
        Envelope.Process(buffer.AsSpan(offset, read));
        return read;
    }
}
