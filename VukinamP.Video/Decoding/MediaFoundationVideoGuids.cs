namespace VukinamP.Video.Decoding;

/// <summary>Media Foundation ključevi atributa i tipovi za sliku (mfapi.h, mfreadwrite.h), kojih nema u NAudio-u.</summary>
internal static class MediaFoundationVideoGuids
{
    // Atributi čitača izvora.
    public static readonly Guid SourceReaderEnableVideoProcessing = new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d");
    public static readonly Guid SourceReaderEnableAdvancedVideoProcessing = new("0f81da2c-b537-4672-a8b2-a681b17307a3");
    public static readonly Guid SourceReaderD3DManager = new("ec822da2-e1e9-4b29-a0d8-563c719f5269");
    public static readonly Guid SourceReaderDisableDxva = new("aa456cfd-3943-4a1e-a77d-1838c0ea2e35");
    public static readonly Guid ReadWriteEnableHardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");
    public static readonly Guid ReadWriteDisableConverters = new("98d5b065-1374-4847-8d5d-31520fee7156");

    // Atributi tipa.
    public static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    public static readonly Guid FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    public static readonly Guid PixelAspectRatio = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    public static readonly Guid DefaultStride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    public static readonly Guid InterlaceMode = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    public static readonly Guid AverageBitrate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");

    // Atribut opisa prezentacije: trajanje (100 ns).
    public static readonly Guid PresentationDuration = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");

    public static readonly Guid MediaTypeVideo = new("73646976-0000-0010-8000-00aa00389b71");

    /// <summary>RGB32 (BGRX u memoriji), izlaz pretvarača boja.</summary>
    public static readonly Guid VideoFormatRgb32 = new("00000016-0000-0010-8000-00aa00389b71");

    /// <summary>H.264, za sintetički video u testovima.</summary>
    public static readonly Guid VideoFormatH264 = FromFourCc("H264");

    /// <summary>Osnova GUID-a podtipova: FourCC je u prvom delu (Data1).</summary>
    private const string FourCcSuffix = "-0000-0010-8000-00aa00389b71";

    /// <summary>Podtip po FourCC kodu, npr. "H264".</summary>
    public static Guid FromFourCc(string fourCc)
    {
        ArgumentNullException.ThrowIfNull(fourCc);
        ArgumentOutOfRangeException.ThrowIfNotEqual(fourCc.Length, 4, nameof(fourCc));

        uint value = 0;
        for (var index = 3; index >= 0; index--)
        {
            value = (value << 8) | fourCc[index];
        }

        return new Guid(value.ToString("x8", System.Globalization.CultureInfo.InvariantCulture) + FourCcSuffix);
    }
}
