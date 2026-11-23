using NAudio.Dsp;
using NAudio.Wave;

namespace VukinamP.Audio.Conversion;

/// <summary>
/// Menja frekvenciju uzorkovanja (npr. 44,1 kHz pesma na 48 kHz uređaju) WDL resamplerom u sinc režimu.
/// </summary>
/// <remarks>
/// Ugrađeni <c>WdlResamplingSampleProvider</c> koristi linearnu interpolaciju, koja na 44,1 → 48 kHz vidljivo guši
/// visoke tonove. Sinc filter čuva ceo čujni opseg, a pri smanjenju frekvencije odseca ono što bi se preklopilo.
/// Kašnjenje filtera je pola sinc prozora (oko 0,7 ms), pa se toliko na kraju pesme izgubi; to se ne čuje.
/// Radi na dekoder niti; interni baferi resamplera rastu samo po potrebi.
/// </remarks>
public sealed class ResamplingSampleProvider : ISampleProvider
{
    // Dužina sinc prozora u uzorcima ulaza; veća je oštrija granica, ali skuplje računanje.
    private const int SincSize = 64;

    // Koliko međukoraka ima tabela filtera između dva uzorka; filter se između njih interpolira.
    private const int SincInterpolationSize = 32;

    private readonly ISampleProvider _source;
    private readonly WdlResampler _resampler;
    private readonly int _channels;

    /// <param name="source">Izvor u IEEE float formatu.</param>
    /// <param name="sampleRate">Nova frekvencija.</param>
    public ResamplingSampleProvider(ISampleProvider source, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);

        _source = source;
        _channels = source.WaveFormat.Channels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, _channels);

        _resampler = new WdlResampler();
        _resampler.SetMode(interp: true, filtercnt: 0, sinc: true, sinc_size: SincSize, sinc_interpsize: SincInterpolationSize);
        _resampler.SetFeedMode(false);
        _resampler.SetRates(source.WaveFormat.SampleRate, sampleRate);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        var framesRequested = count / _channels;
        if (framesRequested == 0)
        {
            return 0;
        }

        while (true)
        {
            var framesNeeded = _resampler.ResamplePrepare(framesRequested, _channels, out var input, out var inputOffset);
            var framesIn = _source.Read(input, inputOffset, framesNeeded * _channels) / _channels;
            var framesOut = _resampler.ResampleOut(buffer, offset, framesIn, framesRequested, _channels);

            // Nula izlaza znači kraj samo kad je i izvor gotov; kratko čitanje izvora samo puni filter.
            if (framesOut > 0 || framesIn == 0)
            {
                return framesOut * _channels;
            }
        }
    }
}
