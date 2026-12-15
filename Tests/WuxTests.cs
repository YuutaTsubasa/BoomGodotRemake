using System.Buffers.Binary;
using System.Security.Cryptography;
using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class WuxTests
{
    private const int BLOCK_START = 0, KEY_LENGTH = 16, SECTOR = 32768, TABLE = 32, HEADER = 1024;
    private const int COUNT = 7, IMAGE_BYTES = COUNT * SECTOR, TICKET_SECTOR = 2, CLUSTER_SECTOR = 3;
    private const int STRIDE = sizeof(int), KEY_OFFSET = 447, SECTORS_PER_BLOCK = 2;
    private const byte LAST_PAYLOAD_BYTE = 1, NEXT_PAYLOAD_BYTE = 2;
    private const int BLOCK = SECTOR * SECTORS_PER_BLOCK, PAYLOAD = BLOCK - HEADER;
    private const int FORMAT_OFFSET = 8, LENGTH_OFFSET = 16, MAGIC = 0x30585557, HEADER_SIZE = 4;
    private const string FORMAT = "bink";
    private static readonly byte[] KEY = new byte[KEY_LENGTH];
    private static readonly WuxLayout LAYOUT = new(TICKET_SECTOR, CLUSTER_SECTOR, FORMAT);

    [TestMethod]
    public void ReconstructsAFileAcrossHashHeadersAndRemappedSectors()
    {
        using var aes = Aes.Create();
        aes.Key = KEY;
        var image = _Image(aes);
        using var stream = new MemoryStream(image);
        var disc = new WuxReader(stream, LAYOUT, KEY, KEY);
        byte[] expected = [LAST_PAYLOAD_BYTE, NEXT_PAYLOAD_BYTE];
        CollectionAssert.AreEqual(expected, disc.Read(PAYLOAD - 1, expected.Length));
    }

    [TestMethod]
    public void RejectsATruncatedSectorTable()
    {
        using var stream = new MemoryStream(new byte[HEADER_SIZE]);
        Assert.ThrowsExactly<InvalidDataException>(() => new WuxReader(stream, LAYOUT, KEY, KEY));
    }

    private static byte[] _Image(Aes aes)
    {
        var bytes = new byte[IMAGE_BYTES + SECTOR];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, MAGIC);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(FORMAT_OFFSET), SECTOR);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(LENGTH_OFFSET), IMAGE_BYTES);
        Array.ForEach(Enumerable.Range(0, COUNT).ToArray(), index =>
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(TABLE + index * STRIDE), COUNT - 1 - index));
        var ticket = new byte[SECTOR];
        _Encrypt(aes, KEY).CopyTo(ticket, KEY_OFFSET);
        _Encrypt(aes, ticket).CopyTo(bytes, (COUNT - TICKET_SECTOR) * SECTOR);
        var contents = new byte[PAYLOAD];
        contents[^1] = LAST_PAYLOAD_BYTE;
        _WriteBlock(bytes, aes, CLUSTER_SECTOR, contents);
        contents[0] = NEXT_PAYLOAD_BYTE;
        _WriteBlock(bytes, aes, CLUSTER_SECTOR + SECTORS_PER_BLOCK, contents);
        return bytes;
    }

    private static void _WriteBlock(byte[] image, Aes aes, int sector, byte[] contents)
    {
        var data = new byte[BLOCK];
        _Encrypt(aes, new byte[HEADER]).CopyTo(data, BLOCK_START);
        _Encrypt(aes, contents).CopyTo(data, HEADER);
        Array.Copy(data, BLOCK_START, image, (COUNT - sector) * SECTOR, SECTOR);
        Array.Copy(data, SECTOR, image, (COUNT - sector - 1) * SECTOR, SECTOR);
    }

    private static byte[] _Encrypt(Aes aes, byte[] bytes) => aes.EncryptCbc(bytes, KEY, PaddingMode.None);
}
