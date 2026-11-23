using System.Runtime.InteropServices;

namespace VukinamP.UI.Taskbar;

/// <summary>Windows <c>THUMBBUTTON</c>: jedno dugme u pregledu prozora na traci zadataka.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ThumbButton
{
    public const int TipLength = 260;

    // THB_*: koja polja važe.
    public const uint MaskIcon = 0x2;
    public const uint MaskTooltip = 0x4;
    public const uint MaskFlags = 0x8;

    // THBF_*: stanje dugmeta.
    public const uint FlagEnabled = 0x0;

    public uint Mask;
    public uint Id;
    public uint Bitmap;
    public nint Icon;
    public fixed char Tip[TipLength];
    public uint Flags;

    /// <summary>Upisuje opis (skraćen na dužinu polja, sa nulom na kraju).</summary>
    public void SetTip(string text)
    {
        var length = Math.Min(text.Length, TipLength - 1);
        for (var i = 0; i < length; i++)
        {
            Tip[i] = text[i];
        }

        Tip[length] = '\0';
    }
}
