using NAudio.Wave;
using VukinamP.Audio.Formats;

namespace VukinamP.Audio.Mixing;

/// <summary>
/// Sabira 2–3 deck-a u jedan stereo tok. Uvek vraća pun traženi broj uzoraka (bez ulaza: tišina),
/// pa izlaz nikad ne stane sam.
/// </summary>
/// <remarks>
/// <para>
/// Spisak ulaza se menja zamenom reference (copy-on-write): <see cref="Add"/> i <see cref="Remove"/> prave nov niz
/// na niti kontrolera, a audio nit u <see cref="Read"/> uzme jedan snimak i nikad ne čeka.
/// Uklonjen ulaz može još jednom da bude pročitan iz starog snimka; zato deck posle <c>Dispose</c> bezbedno vraća kraj.
/// </para>
/// <para>
/// Blok se obrađuje u dve faze: prvo ulazi koji čekaju prethodnika (<see cref="MixerInput.CreateSuccessor"/>) odluče
/// da li kreću u ovom bloku i na kom okviru, pa se tek onda čitaju svi ulazi. Tako sledeća pesma kreće na tačnom
/// okviru i usred bloka, a prethodna počinje da se utišava baš tu.
/// </para>
/// <para><see cref="Read"/> ne alocira: ulazi se čitaju kroz unapred napravljen bafer, u komadima ako je blok veći.</para>
/// </remarks>
public sealed class AudioMixer : ISampleProvider
{
    // Veličina pomoćnog bafera; veći blok audio niti se obrađuje u više komada.
    private const int ScratchFrames = 4_096;

    private readonly float[] _scratch = new float[ScratchFrames * MixFormat.Channels];
    private readonly Lock _writeGate = new();
    private MixerInput[] _inputs = [];
    private long _crossfadeFrames;

    // Samo audio nit: redni broj bloka, da ulaz zna da je prethodnik završio baš u ovom bloku.
    private long _block;

    public AudioMixer(int sampleRate)
    {
        WaveFormat = MixFormat.Create(sampleRate);
    }

    public WaveFormat WaveFormat { get; }

    /// <summary>Snimak trenutnih ulaza.</summary>
    public IReadOnlyList<MixerInput> Inputs => Volatile.Read(ref _inputs);

    /// <summary>
    /// Koliko okvira se kraj pesme preklapa sa početkom sledeće (crossfade); 0 je gapless. Važi od sledećeg bloka,
    /// i za ulaz koji već čeka. Bilo koja nit.
    /// </summary>
    public long CrossfadeFrames
    {
        get => Volatile.Read(ref _crossfadeFrames);
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            Volatile.Write(ref _crossfadeFrames, value);
        }
    }

    /// <summary>Dodaje ulaz; ulaz koji je već tu se ne dodaje ponovo. Format mora biti isti kao format miksera.</summary>
    public void Add(MixerInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!input.WaveFormat.Equals(WaveFormat))
        {
            throw new ArgumentException("Ulaz nije u formatu miksera.", nameof(input));
        }

        lock (_writeGate)
        {
            if (Array.IndexOf(_inputs, input) >= 0)
            {
                return;
            }

            Volatile.Write(ref _inputs, [.. _inputs, input]);
        }
    }

    /// <summary>Uklanja ulaz; vraća <see langword="false"/> ako ga nije bilo. Ulaz se ne zatvara.</summary>
    public bool Remove(MixerInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        lock (_writeGate)
        {
            var index = Array.IndexOf(_inputs, input);
            if (index < 0)
            {
                return false;
            }

            Volatile.Write(ref _inputs, [.. _inputs[..index], .. _inputs[(index + 1)..]]);
            return true;
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        var output = buffer.AsSpan(offset, count);
        output.Clear();

        var inputs = Volatile.Read(ref _inputs);
        var frames = count / MixFormat.Channels;
        var crossfadeFrames = Volatile.Read(ref _crossfadeFrames);
        var block = ++_block;

        foreach (var input in inputs)
        {
            input.PlanStart(frames, crossfadeFrames);
        }

        foreach (var input in inputs)
        {
            input.Mix(output, _scratch, block);
        }

        return count;
    }
}
