using System.Buffers.Binary;
using System.Text;

namespace VukinamP.Sources.FileSearch.Everything;

/// <summary>
/// Čita odgovor programa Everything (<c>EVERYTHING_IPC_LIST2</c>): ukupan broj, broj stavki u odgovoru, od koje
/// stavke, koja polja i redosled (pet 32-bitnih brojeva), pa za svaku stavku oznake i položaj njenih podataka od
/// početka odgovora. Svaki položaj i dužina se proveravaju; neispravan odgovor je <see cref="FormatException"/>.
/// </summary>
public static class EverythingReply
{
    private const int HeaderSize = 5 * sizeof(uint);
    private const int ItemSize = 2 * sizeof(uint);
    private const long UnknownValue = -1;

    /// <summary>Najveće vreme koje Windows zna da pretvori (FILETIME).</summary>
    private static readonly long MaxFileTime = DateTime.MaxValue.ToFileTimeUtc();

    /// <exception cref="FormatException">Odgovor nije ispravan.</exception>
    public static FileSearchPage Parse(ReadOnlySpan<byte> data, FileSearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (data.Length < HeaderSize)
        {
            throw new FormatException("Odgovor programa Everything je prekratak.");
        }

        var total = BinaryPrimitives.ReadUInt32LittleEndian(data);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(data[8..]);
        var fields = BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        if (count > (data.Length - HeaderSize) / ItemSize)
        {
            throw new FormatException("Odgovor programa Everything najavljuje više stavki nego što sadrži.");
        }

        var items = new List<FileSearchItem>((int)count);
        try
        {
            for (var i = 0; i < (int)count; i++)
            {
                var itemStart = HeaderSize + (i * ItemSize);
                var flags = BinaryPrimitives.ReadUInt32LittleEndian(data[itemStart..]);
                var dataOffset = BinaryPrimitives.ReadUInt32LittleEndian(data[(itemStart + sizeof(uint))..]);
                items.Add(ReadItem(data, checked((int)dataOffset), flags, fields));
            }
        }
        catch (OverflowException exception)
        {
            throw new FormatException("Položaj ili dužina u odgovoru programa Everything je prevelika.", exception);
        }

        return new FileSearchPage(query, ClampToInt(total), ClampToInt(offset), items);
    }

    private static FileSearchItem ReadItem(ReadOnlySpan<byte> data, int position, uint flags, uint fields)
    {
        var name = string.Empty;
        var path = string.Empty;
        long size = UnknownValue;
        long modified = UnknownValue;

        if ((fields & EverythingFields.Name) != 0)
        {
            name = ReadText(data, ref position);
        }

        if ((fields & EverythingFields.Path) != 0)
        {
            path = ReadText(data, ref position);
        }

        if ((fields & EverythingFields.FullPathAndName) != 0)
        {
            ReadText(data, ref position);
        }

        if ((fields & EverythingFields.Extension) != 0)
        {
            ReadText(data, ref position);
        }

        if ((fields & EverythingFields.Size) != 0)
        {
            size = ReadInt64(data, ref position);
        }

        if ((fields & EverythingFields.DateCreated) != 0)
        {
            ReadInt64(data, ref position);
        }

        if ((fields & EverythingFields.DateModified) != 0)
        {
            modified = ReadInt64(data, ref position);
        }

        var isDrive = (flags & EverythingFields.DriveItem) != 0;
        var isFolder = isDrive || (flags & EverythingFields.FolderItem) != 0;
        return new FileSearchItem(
            name,
            path,
            isFolder,
            isDrive,
            isFolder || size < 0 ? null : size,
            modified <= 0 || modified > MaxFileTime ? null : DateTime.FromFileTimeUtc(modified));
    }

    private static string ReadText(ReadOnlySpan<byte> data, ref int position)
    {
        var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(Slice(data, position, sizeof(uint))));
        position += sizeof(uint);
        var bytes = checked((length + 1) * sizeof(char));
        var text = Encoding.Unicode.GetString(Slice(data, position, length * sizeof(char)));
        Slice(data, position, bytes);
        position += bytes;
        return text;
    }

    private static long ReadInt64(ReadOnlySpan<byte> data, ref int position)
    {
        var value = BinaryPrimitives.ReadInt64LittleEndian(Slice(data, position, sizeof(long)));
        position += sizeof(long);
        return value;
    }

    private static ReadOnlySpan<byte> Slice(ReadOnlySpan<byte> data, int start, int length)
    {
        if (start < 0 || length < 0 || start > data.Length - length)
        {
            throw new FormatException("Podatak u odgovoru programa Everything je van granica.");
        }

        return data.Slice(start, length);
    }

    private static int ClampToInt(uint value) => value > int.MaxValue ? int.MaxValue : (int)value;
}
