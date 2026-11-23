using System.Runtime.InteropServices;
using NAudio.Wave;
using VukinamP.Core.Media;

namespace VukinamP.Audio.Decoding;

/// <summary>
/// Otvara lokalni audio fajl za dekodovanje preko Media Foundation-a (MP3, AAC/M4A, audio iz MP4, WAV, FLAC).
/// Izlaz je uvek IEEE float, u izvornoj frekvenciji i broju kanala fajla.
/// </summary>
/// <remarks>
/// Čitač ne drži Media Foundation objekat sa niti koja ga je otvorila: pravi ga ponovo pri prvom čitanju,
/// pa sme da se otvori na jednoj niti (npr. UI), a čita sa druge (audio ili dekoder nit).
/// </remarks>
public static class AudioFileOpener
{
    // HRESULT-ovi koji znače da fajl ne postoji.
    private const int ErrorFileNotFound = unchecked((int)0x80070002);
    private const int ErrorPathNotFound = unchecked((int)0x80070003);

    // Media Foundation ne prepoznaje format ili u fajlu nema audio zapisa.
    private const int MfUnsupportedByteStreamType = unchecked((int)0xC00D36C4);
    private const int MfInvalidMediaType = unchecked((int)0xC00D36B4);
    private const int MfInvalidStreamNumber = unchecked((int)0xC00D36B3);
    private const int MfTopologyCodecNotFound = unchecked((int)0xC00D5212);
    private const int MfNoMoreTypes = unchecked((int)0xC00D36B9);

    /// <summary>Otvara fajl; baca <see cref="AudioFileOpenException"/> sa razlogom ako ne uspe.</summary>
    /// <param name="path">Puna putanja lokalnog fajla.</param>
    public static WaveStream Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new AudioFileOpenException(path, MediaOpenError.NotFound);
        }

        try
        {
            return new MediaFoundationReader(path, CreateSettings());
        }
        catch (COMException exception)
        {
            throw new AudioFileOpenException(path, Classify(exception.HResult), exception);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new AudioFileOpenException(path, MediaOpenError.NotFound, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AudioFileOpenException(path, MediaOpenError.Unreadable, exception);
        }
    }

    private static MediaFoundationReader.MediaFoundationReaderSettings CreateSettings() => new()
    {
        RequestFloatOutput = true,
        // Novi čitač pri prvom Read-u: otvaranje i čitanje mogu biti na različitim nitima.
        SingleReaderObject = false,
        RepositionInRead = true,
    };

    private static MediaOpenError Classify(int hresult) => hresult switch
    {
        ErrorFileNotFound or ErrorPathNotFound => MediaOpenError.NotFound,
        MfUnsupportedByteStreamType
            or MfInvalidMediaType
            or MfInvalidStreamNumber
            or MfTopologyCodecNotFound
            or MfNoMoreTypes => MediaOpenError.UnsupportedFormat,
        _ => MediaOpenError.Unreadable,
    };
}
