using NAudio.Wave;

namespace VukinamP.Audio.Engine;

/// <summary>
/// Otvara izvor pesme ispočetka (npr. <c>() =&gt; AudioFileOpener.Open(path)</c>). Engine ga zove u pozadini pri
/// pripremi pesme i ponovo pri svakom seek-u, jer seek pravi nov deck na ciljnoj poziciji.
/// </summary>
/// <returns>Nov izvor; engine preuzima vlasništvo i zatvara ga.</returns>
public delegate WaveStream AudioSourceOpener();
