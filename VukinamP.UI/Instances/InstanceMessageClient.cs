using System.IO.Pipes;
using System.Text;

namespace VukinamP.UI.Instances;

/// <summary>Druga instanca: predaje izvore prvoj preko named pipe-a i dozvoljava joj da izdigne prozor.</summary>
public static class InstanceMessageClient
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Šalje izvore instanci koja sluša na <paramref name="pipeName"/>. Vraća false kad je nema ili se ne javi za
    /// <paramref name="timeout"/> (npr. upravo se gasi).
    /// </summary>
    public static bool TrySend(string pipeName, IReadOnlyList<string> sources, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        ArgumentNullException.ThrowIfNull(sources);

        var bytes = Utf8.GetBytes(InstanceMessage.Encode(sources));
        try
        {
            // CurrentUserOnly: pipe mora da pripada istom korisniku (tuđi proces ne može da se predstavi kao plejer).
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(timeout);

            // Pre poruke: prva instanca na poruku izdiže prozor, a to sme samo uz dozvolu procesa koji je korisnik pokrenuo.
            if (NativeMethods.GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var serverProcessId))
            {
                NativeMethods.AllowSetForegroundWindow(serverProcessId);
            }

            pipe.Write(bytes);
            pipe.Flush();
            pipe.WaitForPipeDrain();
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
