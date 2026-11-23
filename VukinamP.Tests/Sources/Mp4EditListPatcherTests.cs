using System.Buffers.Binary;
using System.Text;
using VukinamP.Sources.YouTube;
using VukinamP.Tests.Infrastructure;

namespace VukinamP.Tests.Sources;

/// <summary>
/// Uklanjanje edit liste iz YouTube m4a (DASH) fajla na veštački sklopljenim MP4 fajlovima: menja se samo tip okvira
/// <c>edts</c> u <c>moov/trak</c>, dužina i ostali bajtovi ostaju isti. (Na pravim fajlovima iz keša provereno ručno:
/// pre popravke Media Foundation ne daje nijedan uzorak, posle daje zvuk.)
/// </summary>
public sealed class Mp4EditListPatcherTests : IDisposable
{
    private readonly TempDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void EditListInTrack_IsRenamedToFree_RestUnchanged()
    {
        var original = Concat(
            Box("ftyp", Ascii("dash"), new byte[8]),
            Box("moov", Box("mvhd", new byte[100]), Box("trak", Box("tkhd", new byte[84]), Box("edts", Box("elst", new byte[16])), Box("mdia", new byte[40]))),
            Box("sidx", new byte[30]),
            Box("moof", new byte[20]),
            Box("mdat", Ascii("....edts....")));
        var path = Write(original);

        Assert.Equal(1, Mp4EditListPatcher.Patch(path));

        var patched = File.ReadAllBytes(path);
        Assert.Equal(original.Length, patched.Length);
        var differences = Enumerable.Range(0, original.Length).Where(i => original[i] != patched[i]).ToList();
        Assert.Equal(4, differences.Count);
        Assert.Equal("free", Encoding.ASCII.GetString(patched, differences[0], 4));
        Assert.Contains("....edts....", Encoding.ASCII.GetString(patched), StringComparison.Ordinal);
    }

    [Fact]
    public void SecondPatch_DoesNothing()
    {
        var path = Write(Concat(Box("ftyp", new byte[8]), Box("moov", Box("trak", Box("edts", new byte[4])))));

        Assert.Equal(1, Mp4EditListPatcher.Patch(path));
        Assert.Equal(0, Mp4EditListPatcher.Patch(path));
        Assert.Empty(Mp4EditListPatcher.FindEditBoxes(path));
    }

    [Fact]
    public void EveryTrack_IsPatched()
    {
        var path = Write(Concat(Box("moov", Box("trak", Box("edts", new byte[4])), Box("trak", Box("edts", new byte[4])))));

        Assert.Equal(2, Mp4EditListPatcher.Patch(path));
    }

    [Fact]
    public void WithoutEditList_FileIsNotChanged()
    {
        var original = Concat(Box("ftyp", new byte[8]), Box("moov", Box("trak", Box("tkhd", new byte[84]))), Box("mdat", Ascii("edts")));
        var path = Write(original);
        var modified = File.GetLastWriteTimeUtc(path);

        Assert.Equal(0, Mp4EditListPatcher.Patch(path));
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(modified, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void EditListOutsideTrack_IsIgnored()
    {
        var path = Write(Concat(Box("moov", Box("edts", new byte[4])), Box("edts", new byte[4])));

        Assert.Equal(0, Mp4EditListPatcher.Patch(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an mp4 file at all")]
    public void NotMp4_DoesNothing(string content)
    {
        var path = Write(Encoding.ASCII.GetBytes(content));

        Assert.Equal(0, Mp4EditListPatcher.Patch(path));
    }

    [Fact]
    public void TruncatedMovieBox_DoesNothing()
    {
        var whole = Concat(Box("ftyp", new byte[8]), Box("moov", Box("trak", Box("edts", new byte[4]))));
        var path = Write(whole[..^6]);

        Assert.Equal(0, Mp4EditListPatcher.Patch(path));
    }

    private string Write(byte[] content)
    {
        var path = _directory.Combine(Guid.NewGuid().ToString("N") + ".m4a");
        File.WriteAllBytes(path, content);
        return path;
    }

    private static byte[] Box(string type, params byte[][] children)
    {
        var payload = Concat(children);
        var box = new byte[8 + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(box, (uint)box.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(box, 4);
        payload.CopyTo(box, 8);
        return box;
    }

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    private static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(part => part)];
}
