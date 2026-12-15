using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Boom.Pipeline;

[method: JsonConstructor]
public readonly record struct WuxLayout(int TicketSector, int ClusterSector, string Encoding)
{
    public const string BINK = "bink", TGA = "tga", ATLAS = "dds-lz";
    private const int MIN_SECTOR = 1;
    public bool Valid => TicketSector >= MIN_SECTOR && ClusterSector >= MIN_SECTOR && Encoding is BINK or TGA or ATLAS;
}

public sealed class WuxReader
{
    private const int SECTOR = 32768, SECTORS_PER_BLOCK = 2, HASH_AREA = 1024;
    private const int BLOCK = SECTOR * SECTORS_PER_BLOCK, PAYLOAD = BLOCK - HASH_AREA;
    private const int HEADER = 32, SECTOR_FIELD = 8, SIZE_FIELD = 16, ENTRY = 4, LIMIT = 1000000;
    private const int FILE_START = 0, BLOCK_START = 0;
    private const int KEY_SIZE = 16, TITLE_KEY = 447, TITLE_ID = 476, ID_SIZE = 8;
    private const int HASH_SIZE = 20, HASH_COUNT = 16;
    private static readonly byte[] MAGIC = "WUX0"u8.ToArray(), EMPTY_IV = new byte[KEY_SIZE];
    private readonly Stream _stream;
    private readonly byte[] _map;
    private readonly long _base;
    private readonly WuxLayout _layout;
    private readonly byte[] _key;

    public WuxReader(Stream stream, WuxLayout layout, byte[] discKey, byte[] commonKey)
    {
        if (!layout.Valid || stream.Length < HEADER || discKey.Length != KEY_SIZE || commonKey.Length != KEY_SIZE)
            throw new InvalidDataException("Invalid WUX header, layout or key length.");

        _layout = layout;
        _stream = stream;
        _map = _ReadTable();
        _base = (HEADER + _map.Length + SECTOR - 1) / SECTOR * SECTOR;
        _key = _ReadTitleKey(discKey, commonKey);
    }

    public byte[] Read(long offset, int length)
    {
        if (offset < 0 || offset >= (long)LIMIT * PAYLOAD || length <= 0 || length > Reference.MAX_BYTES)
            throw new InvalidDataException("Invalid WUX byte range.");

        var first = (int)(offset / PAYLOAD);
        var skip = (int)(offset % PAYLOAD);
        var count = (skip + length + PAYLOAD - 1) / PAYLOAD;
        var result = new byte[length];
        using var aes = Aes.Create();
        aes.Key = _key;
        Array.ForEach(Enumerable.Range(first, count).ToArray(), index =>
        {
            var bytes = _ReadBlock(aes, index);
            var start = index == first ? skip : BLOCK_START;
            var target = (index - first) * PAYLOAD - skip + start;
            var size = Math.Min(PAYLOAD - start, length - target);
            bytes.AsSpan(start, size).CopyTo(result.AsSpan(target));
        });
        return result;
    }

    private byte[] _ReadTable()
    {
        Span<byte> header = stackalloc byte[HEADER];
        _stream.Position = FILE_START;
        _stream.ReadExactly(header);
        if (!header.StartsWith(MAGIC) || BinaryPrimitives.ReadInt32LittleEndian(header[SECTOR_FIELD..]) != SECTOR)
            throw new InvalidDataException("Expected a WUX image with 32 KiB sectors.");

        var size = BinaryPrimitives.ReadInt64LittleEndian(header[SIZE_FIELD..]);
        if (size <= 0 || size > (long)LIMIT * SECTOR || size % SECTOR != 0)
            throw new InvalidDataException("Invalid WUX logical size.");

        var map = new byte[size / SECTOR * ENTRY];
        if (HEADER + map.Length > _stream.Length)
            throw new InvalidDataException("Truncated WUX sector table.");

        _stream.ReadExactly(map);
        return map;
    }

    private void _Sector(long logical, Span<byte> output)
    {
        if (logical < 0 || logical >= _map.Length / ENTRY)
            throw new InvalidDataException("Sector outside WUX table.");

        var physical = BinaryPrimitives.ReadUInt32LittleEndian(_map.AsSpan((int)logical * ENTRY));
        var position = _base + (long)physical * SECTOR;
        if (position > _stream.Length - SECTOR)
            throw new InvalidDataException("Missing physical WUX sector.");

        _stream.Position = position;
        _stream.ReadExactly(output);
    }

    private byte[] _ReadTitleKey(byte[] disc, byte[] common)
    {
        var previous = new byte[SECTOR];
        var current = new byte[SECTOR];
        _Sector(_layout.TicketSector - 1, previous);
        _Sector(_layout.TicketSector, current);
        using var aes = Aes.Create();
        aes.Key = disc;
        var ticket = aes.DecryptCbc(current, previous.AsSpan(^KEY_SIZE), PaddingMode.None);
        var iv = new byte[KEY_SIZE];
        ticket.AsSpan(TITLE_ID, ID_SIZE).CopyTo(iv);
        aes.Key = common;
        return aes.DecryptCbc(ticket.AsSpan(TITLE_KEY, KEY_SIZE), iv, PaddingMode.None);
    }

    private byte[] _ReadBlock(Aes aes, int index)
    {
        var data = new byte[BLOCK];
        var sector = _layout.ClusterSector + (long)index * SECTORS_PER_BLOCK;
        _Sector(sector, data.AsSpan(BLOCK_START, SECTOR));
        _Sector(sector + 1, data.AsSpan(SECTOR));
        var hashes = aes.DecryptCbc(data.AsSpan(BLOCK_START, HASH_AREA), EMPTY_IV, PaddingMode.None);
        var iv = hashes.AsSpan(index % HASH_COUNT * HASH_SIZE, KEY_SIZE);
        return aes.DecryptCbc(data.AsSpan(HASH_AREA), iv, PaddingMode.None);
    }
}
