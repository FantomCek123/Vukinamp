using NAudio.Wave;

namespace VukinamP.Audio.Mixing;

/// <summary>
/// Izvor pesme koji zna koliko mu je ostalo do kraja, pa mikser na tačan okvir zakazuje početak sledeće pesme
/// (gapless ili crossfade). Svojstva čita audio nit, pa ne smeju da čekaju ni da alociraju.
/// </summary>
public interface ITrackSampleProvider : ISampleProvider
{
    /// <summary>Tačan broj okvira do kraja; <see langword="null"/> dok se ne zna.</summary>
    long? RemainingFrames { get; }

    /// <summary>
    /// Dužina cele pesme u okvirima: tačna kad se zna, inače najbolja procena. Služi za ograničenje crossfade-a
    /// na pola pesme.
    /// </summary>
    long LengthFrames { get; }
}
