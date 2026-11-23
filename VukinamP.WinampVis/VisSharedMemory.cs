using System.IO.MemoryMappedFiles;
using System.Text;

namespace VukinamP.WinampVis;

/// <summary>
/// Deljena memorija između VukinamP-a i pomoćnog programa koji pokreće Winamp dodatak: VukinamP upisuje zvuk, stanje i
/// naziv pesme (<see cref="VisFrame"/>) i zahtev za gašenje, a pomoćni program upisuje komandu plejera koju je dodatak
/// poslao Winampu (npr. MilkDrop taster za sledeću pesmu). Čitanje i pisanje zaključava imenovani mutex, pa se sličica
/// nikad ne pročita napola upisana.
/// </summary>
public sealed class VisSharedMemory : IDisposable
{
    public const int Magic = 0x314D5356; // "VSM1"

    private const int MagicOffset = 0;
    private const int SequenceOffset = 4;
    private const int PlayStateOffset = 8;
    private const int QuitOffset = 12;
    private const int PositionOffset = 16;
    private const int LengthOffset = 20;
    private const int CommandOffset = 24;
    private const int SpectrumOffset = 32;
    private const int WaveformOffset = SpectrumOffset + (VisFrame.Samples * VisFrame.Channels);
    private const int TitleOffset = WaveformOffset + (VisFrame.Samples * VisFrame.Channels);
    private const int TitleBytes = (VisFrame.MaxTitleLength + 1) * sizeof(char);

    /// <summary>Ukupna veličina memorije.</summary>
    public const int Size = TitleOffset + TitleBytes;

    private static readonly TimeSpan LockTimeout = TimeSpan.FromMilliseconds(200);

    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly Mutex _lock;
    private readonly byte[] _titleBuffer = new byte[TitleBytes];

    private VisSharedMemory(MemoryMappedFile file, Mutex mutex)
    {
        _file = file;
        _view = file.CreateViewAccessor(0, Size);
        _lock = mutex;
    }

    public string Name { get; private init; } = string.Empty;

    /// <summary>Ime deljene memorije za proces <paramref name="processId"/> (jedna po pokrenutom VukinamP-u).</summary>
    public static string GetName(int processId) => $"VukinamP.Vis.{processId}";

    /// <summary>Pravi memoriju (VukinamP).</summary>
    public static VisSharedMemory Create(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var file = MemoryMappedFile.CreateOrOpen(name, Size);
        var memory = new VisSharedMemory(file, new Mutex(initiallyOwned: false, name + ".Lock")) { Name = name };
        memory._view.Write(MagicOffset, Magic);
        return memory;
    }

    /// <summary>Otvara postojeću memoriju (pomoćni program); null kad je nema ili nije VukinamP memorija.</summary>
    public static VisSharedMemory? Open(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        try
        {
            var file = MemoryMappedFile.OpenExisting(name);
            var memory = new VisSharedMemory(file, new Mutex(initiallyOwned: false, name + ".Lock")) { Name = name };
            if (memory._view.ReadInt32(MagicOffset) != Magic)
            {
                memory.Dispose();
                return null;
            }

            return memory;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Koliko je sličica upisano (raste pri svakom upisu).</summary>
    public int Sequence => _view.ReadInt32(SequenceOffset);

    /// <summary>VukinamP traži da se dodatak ugasi.</summary>
    public bool IsQuitRequested => _view.ReadInt32(QuitOffset) != 0;

    public void RequestQuit(bool quit = true) => _view.Write(QuitOffset, quit ? 1 : 0);

    public void Write(VisFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        WithLock(() =>
        {
            _view.Write(PlayStateOffset, frame.PlayState);
            _view.Write(PositionOffset, frame.PositionMilliseconds);
            _view.Write(LengthOffset, frame.LengthMilliseconds);
            _view.WriteArray(SpectrumOffset, frame.Spectrum, 0, frame.Spectrum.Length);
            _view.WriteArray(WaveformOffset, frame.Waveform, 0, frame.Waveform.Length);

            Array.Clear(_titleBuffer);
            var title = frame.Title.Length > VisFrame.MaxTitleLength ? frame.Title[..VisFrame.MaxTitleLength] : frame.Title;
            Encoding.Unicode.GetBytes(title, 0, title.Length, _titleBuffer, 0);
            _view.WriteArray(TitleOffset, _titleBuffer, 0, _titleBuffer.Length);
            _view.Write(SequenceOffset, _view.ReadInt32(SequenceOffset) + 1);
        });
    }

    public void Read(VisFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        WithLock(() =>
        {
            frame.PlayState = _view.ReadInt32(PlayStateOffset);
            frame.PositionMilliseconds = _view.ReadInt32(PositionOffset);
            frame.LengthMilliseconds = _view.ReadInt32(LengthOffset);
            _view.ReadArray(SpectrumOffset, frame.Spectrum, 0, frame.Spectrum.Length);
            _view.ReadArray(WaveformOffset, frame.Waveform, 0, frame.Waveform.Length);
            _view.ReadArray(TitleOffset, _titleBuffer, 0, _titleBuffer.Length);
            var text = Encoding.Unicode.GetString(_titleBuffer);
            var end = text.IndexOf('\0', StringComparison.Ordinal);
            frame.Title = end < 0 ? text : text[..end];
        });
    }

    /// <summary>Pomoćni program javlja komandu plejera (Winamp WM_COMMAND, npr. 40048 sledeća pesma).</summary>
    public void PostCommand(int command) => _view.Write(CommandOffset, command);

    /// <summary>VukinamP uzima poslednju komandu (0 kad je nema) i briše je.</summary>
    public int TakeCommand()
    {
        var command = 0;
        WithLock(() =>
        {
            command = _view.ReadInt32(CommandOffset);
            _view.Write(CommandOffset, 0);
        });
        return command;
    }

    public void Dispose()
    {
        _view.Dispose();
        _file.Dispose();
        _lock.Dispose();
    }

    // Ako drugi proces drži bravu predugo (ili je pao držeći je), sličica se piše i bez nje.
    private void WithLock(Action action)
    {
        var owned = false;
        try
        {
            try
            {
                owned = _lock.WaitOne(LockTimeout);
            }
            catch (AbandonedMutexException)
            {
                owned = true;
            }

            action();
        }
        finally
        {
            if (owned)
            {
                _lock.ReleaseMutex();
            }
        }
    }
}
