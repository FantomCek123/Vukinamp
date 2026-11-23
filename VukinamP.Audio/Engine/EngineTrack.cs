using VukinamP.Audio.Decks;
using VukinamP.Audio.Mixing;
using VukinamP.Core.Engine;

namespace VukinamP.Audio.Engine;

/// <summary>
/// Pesma u engine-u, od pripreme (<see cref="AudioEngine.PrepareAsync"/>) do kraja. Ista je i posle seek-a,
/// iako seek iza nje zameni deck novim na ciljnoj poziciji.
/// </summary>
/// <remarks>
/// Svojstva smeju da se čitaju sa bilo koje niti. Pripremljena pesma koja se ne pusti mora da se zatvori
/// (<see cref="Dispose"/>), da dekoder stane i fajl se oslobodi; engine sam zatvara pesme koje su odsvirane
/// ili zamenjene.
/// </remarks>
public sealed class EngineTrack : IEngineTrack
{
    private const long NoPendingSeek = -1;

    private readonly AudioEngine _engine;
    private volatile Deck _deck;
    private volatile bool _isDone;
    private long _pendingSeekTicks = NoPendingSeek;
    private double _gainDecibels;

    internal EngineTrack(AudioEngine engine, AudioSourceOpener opener, Deck deck)
    {
        _engine = engine;
        Opener = opener;
        _deck = deck;
    }

    /// <summary>Pozicija onoga što je mikser pročitao; za vreme seek-a cilj seek-a.</summary>
    public TimeSpan Position
    {
        get
        {
            var pending = Interlocked.Read(ref _pendingSeekTicks);
            return pending == NoPendingSeek ? _deck.Position : TimeSpan.FromTicks(pending);
        }
    }

    /// <summary>Trajanje koje prijavljuje dekoder (kod VBR MP3 približno); samo za prikaz.</summary>
    public TimeSpan Duration => _deck.ReportedDuration;

    /// <summary>Koliko je zvuka dekodovano unapred.</summary>
    public TimeSpan BufferedDuration => _deck.BufferedDuration;

    /// <summary>
    /// Tačno vreme do kraja pesme, po broju dekodovanih okvira, čim je dekodovanje gotovo (ostatak je u baferu);
    /// do tada <see langword="null"/>. Po njemu engine zna kad počinje prelaz na sledeću pesmu.
    /// </summary>
    public TimeSpan? RemainingDuration
    {
        get
        {
            var deck = _deck;
            return deck.RemainingFrames is { } frames
                ? TimeSpan.FromTicks(frames * TimeSpan.TicksPerSecond / deck.WaveFormat.SampleRate)
                : null;
        }
    }

    /// <summary>Seek je zatražen, a nov deck još nije spreman.</summary>
    public bool IsSeeking => Interlocked.Read(ref _pendingSeekTicks) != NoPendingSeek;

    /// <summary>Greška dekodera trenutnog deck-a; ako je stigla pre ijednog zvuka, pesma ne može da se pusti.</summary>
    public Exception? Error => _deck.Error;

    /// <summary>Koliko je zvuka dekodovano pre greške (ili ukupno), od početne pozicije deck-a.</summary>
    public TimeSpan DecodedDuration => TimeSpan.FromTicks(_deck.FramesDecoded * TimeSpan.TicksPerSecond / _deck.WaveFormat.SampleRate);

    /// <summary>Broj underrun-a trenutnog deck-a.</summary>
    public long UnderrunCount => _deck.UnderrunCount;

    /// <summary>Pesma je završena: odsvirana, zamenjena drugom, zaustavljena ili zatvorena. Ne može ponovo da se pusti.</summary>
    public bool IsDone => _isDone;

    /// <summary>Pojačanje pesme (normalizacija glasnoće) u dB, poslednje zadato preko <see cref="AudioEngine.SetTrackGain"/>.</summary>
    public double GainDecibels => Volatile.Read(ref _gainDecibels);

    /// <summary>Isto pojačanje kao linearna vrednost, za nove ulaze miksera (seek); menja ga samo engine pod svojom bravom.</summary>
    internal float Gain { get; private set; } = 1f;

    internal AudioSourceOpener Opener { get; }

    internal Deck Deck
    {
        get => _deck;
        set => _deck = value;
    }

    /// <summary>Ulaz u mikseru dok pesma svira; menja ga samo engine pod svojom bravom.</summary>
    internal MixerInput? Input { get; set; }

    /// <summary>Zatvara pesmu odmah, bez fade-a; ako je svirala, engine staje.</summary>
    public void Dispose() => _engine.Release(this);

    internal void SetGain(double decibels, float gain)
    {
        Volatile.Write(ref _gainDecibels, decibels);
        Gain = gain;
    }

    internal void SetPendingSeek(TimeSpan position) => Interlocked.Exchange(ref _pendingSeekTicks, position.Ticks);

    internal void ClearPendingSeek() => Interlocked.Exchange(ref _pendingSeekTicks, NoPendingSeek);

    internal void MarkDone()
    {
        ClearPendingSeek();
        _isDone = true;
    }
}
