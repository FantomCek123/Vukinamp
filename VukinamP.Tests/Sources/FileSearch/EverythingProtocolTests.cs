using System.Buffers.Binary;
using System.Text;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Everything;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>Upit i odgovor u formatu programa Everything (IPC, verzija 2), bez pokretanja Everything-a.</summary>
public sealed class EverythingProtocolTests
{
    private static readonly string AudioFilter = FileSearchFilters.ToEverythingSearch(FileSearchFilter.Audio);

    [Theory]
    [InlineData("", FileSearchFilter.Everything, false, "")]
    [InlineData("  abba  ", FileSearchFilter.Everything, false, "abba")]
    [InlineData("", FileSearchFilter.Folder, false, "folder:")]
    [InlineData("love|hate", FileSearchFilter.Everything, false, "<love|hate>")]
    [InlineData("^01.*\\.mp3$", FileSearchFilter.Everything, true, "regex:^01.*\\.mp3$")]
    [InlineData("love|hate", FileSearchFilter.Everything, true, "regex:\"love|hate\"")]
    [InlineData("a b", FileSearchFilter.Everything, true, "regex:\"a b\"")]
    public void BuildSearch_CombinesTextAndFilter(string text, FileSearchFilter filter, bool regex, string expected)
    {
        var query = new FileSearchQuery(text, filter, new FileSearchOptions(false, false, false, false, regex), FileSearchSort.Default);

        Assert.Equal(expected, EverythingQuery.BuildSearch(query));
    }

    [Fact]
    public void BuildSearch_AddsExtensionFilterAfterText()
    {
        var query = new FileSearchQuery("abba", FileSearchFilter.Audio, default, FileSearchSort.Default);

        Assert.Equal("abba " + AudioFilter, EverythingQuery.BuildSearch(query));
        Assert.StartsWith("ext:aac;", AudioFilter, StringComparison.Ordinal);
        Assert.Contains(";mp3;", AudioFilter, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchFlags_AndSortTypes_UseEverythingNumbers()
    {
        Assert.Equal(0u, EverythingQuery.GetSearchFlags(default));
        Assert.Equal(0x01u | 0x02u | 0x04u | 0x10u, EverythingQuery.GetSearchFlags(new FileSearchOptions(true, true, true, true, Regex: true)));

        Assert.Equal(1u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.Name, false)));
        Assert.Equal(2u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.Name, true)));
        Assert.Equal(3u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.Path, false)));
        Assert.Equal(6u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.Size, true)));
        Assert.Equal(13u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.DateModified, false)));
        Assert.Equal(14u, EverythingQuery.GetSortType(new FileSearchSort(FileSearchSortColumn.DateModified, true)));
    }

    [Fact]
    public void BuildRequest_HasHeaderThenNullTerminatedUtf16Text()
    {
        var query = new FileSearchQuery("ćao", FileSearchFilter.Everything, new FileSearchOptions(MatchCase: true, false, false, false, false), new FileSearchSort(FileSearchSortColumn.Size, true));

        var request = EverythingQuery.BuildRequest(query, offset: 512, count: 256, replyWindow: 0x1234, replyId: 7);

        Assert.Equal(28 + 8, request.Length);
        Assert.Equal(0x1234u, ReadUInt32(request, 0));
        Assert.Equal(7u, ReadUInt32(request, 4));
        Assert.Equal(1u, ReadUInt32(request, 8));
        Assert.Equal(512u, ReadUInt32(request, 12));
        Assert.Equal(256u, ReadUInt32(request, 16));
        Assert.Equal(0x53u, ReadUInt32(request, 20));
        Assert.Equal(6u, ReadUInt32(request, 24));
        Assert.Equal("ćao", Encoding.Unicode.GetString(request, 28, 6));
        Assert.Equal(0, request[^1] | request[^2]);
    }

    [Fact]
    public void Parse_ReadsItems_FoldersAndUnknownValues()
    {
        var modified = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var reply = new ReplyBuilder(total: 100, offset: 10, fields: 0x53)
            .Add(0, w => w.Text("Song.mp3").Text(@"C:\Muzika").Int64(4_000_000).Int64(modified.ToFileTimeUtc()))
            .Add(1, w => w.Text("Album").Text(@"C:\Muzika").Int64(-1).Int64(-1))
            .Add(2, w => w.Text("D:").Text(string.Empty).Int64(-1).Int64(-1))
            .Build();
        var query = new FileSearchQuery("x", FileSearchFilter.Everything, default, FileSearchSort.Default);

        var page = EverythingReply.Parse(reply, query);

        Assert.Same(query, page.Query);
        Assert.Equal(100, page.TotalCount);
        Assert.Equal(10, page.Offset);
        Assert.Equal(new FileSearchItem("Song.mp3", @"C:\Muzika", false, false, 4_000_000, modified), page.Items[0]);
        Assert.Equal(@"C:\Muzika\Song.mp3", page.Items[0].FullPath);
        Assert.Equal(new FileSearchItem("Album", @"C:\Muzika", true, false, null, null), page.Items[1]);
        Assert.True(page.Items[2].IsDrive);
        Assert.Equal(@"D:\", page.Items[2].FullPath);
    }

    [Fact]
    public void Parse_SkipsFieldsItDoesNotUse()
    {
        // Ime, putanja, puna putanja, ekstenzija, veličina, vreme nastanka i izmene.
        var reply = new ReplyBuilder(total: 1, offset: 0, fields: 0x7F)
            .Add(0, w => w.Text("a.mp3").Text(@"C:\x").Text(@"C:\x\a.mp3").Text("mp3").Int64(5).Int64(1).Int64(DateTime.UtcNow.ToFileTimeUtc()))
            .Build();

        var item = Assert.Single(EverythingReply.Parse(reply, new FileSearchQuery(null, FileSearchFilter.Everything, default, FileSearchSort.Default)).Items);

        Assert.Equal("a.mp3", item.Name);
        Assert.Equal(5, item.Size);
        Assert.NotNull(item.ModifiedUtc);
    }

    [Fact]
    public void Parse_RejectsDamagedReplies()
    {
        var query = new FileSearchQuery(null, FileSearchFilter.Everything, default, FileSearchSort.Default);
        var valid = new ReplyBuilder(total: 1, offset: 0, fields: 0x01).Add(0, w => w.Text("a.mp3")).Build();

        Assert.Throws<FormatException>(() => EverythingReply.Parse(valid.AsSpan(0, 10), query));

        var tooManyItems = (byte[])valid.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(tooManyItems.AsSpan(4), 1000);
        Assert.Throws<FormatException>(() => EverythingReply.Parse(tooManyItems, query));

        var badOffset = (byte[])valid.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(badOffset.AsSpan(24), 100_000);
        Assert.Throws<FormatException>(() => EverythingReply.Parse(badOffset, query));

        var hugeOffset = (byte[])valid.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(hugeOffset.AsSpan(24), uint.MaxValue);
        Assert.Throws<FormatException>(() => EverythingReply.Parse(hugeOffset, query));

        var badLength = (byte[])valid.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(badLength.AsSpan(28), 1_000_000);
        Assert.Throws<FormatException>(() => EverythingReply.Parse(badLength, query));
    }

    private static uint ReadUInt32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset));

    // Pravi odgovor kao Everything: zaglavlje, oznake i položaji stavki, pa podaci stavki.
    private sealed class ReplyBuilder(uint total, uint offset, uint fields)
    {
        private readonly List<(uint Flags, byte[] Data)> _items = [];

        public ReplyBuilder Add(uint flags, Action<ItemWriter> write)
        {
            var writer = new ItemWriter();
            write(writer);
            _items.Add((flags, writer.ToArray()));
            return this;
        }

        public byte[] Build()
        {
            var headerSize = 20 + (_items.Count * 8);
            var result = new List<byte>(new byte[headerSize]);
            var span = new byte[headerSize];
            BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(0), total);
            BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(4), (uint)_items.Count);
            BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(8), offset);
            BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(12), fields);
            BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(16), 1);
            var position = headerSize;
            for (var i = 0; i < _items.Count; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(20 + (i * 8)), _items[i].Flags);
                BinaryPrimitives.WriteUInt32LittleEndian(span.AsSpan(24 + (i * 8)), (uint)position);
                position += _items[i].Data.Length;
            }

            result.Clear();
            result.AddRange(span);
            foreach (var (_, data) in _items)
            {
                result.AddRange(data);
            }

            return [.. result];
        }
    }

    private sealed class ItemWriter
    {
        private readonly List<byte> _bytes = [];

        public ItemWriter Text(string text)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(length, (uint)text.Length);
            _bytes.AddRange(length);
            _bytes.AddRange(Encoding.Unicode.GetBytes(text));
            _bytes.AddRange([0, 0]);
            return this;
        }

        public ItemWriter Int64(long value)
        {
            var bytes = new byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
            _bytes.AddRange(bytes);
            return this;
        }

        public byte[] ToArray() => [.. _bytes];
    }
}
