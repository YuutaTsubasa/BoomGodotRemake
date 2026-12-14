using System.Buffers.Binary;
using System.Security.Cryptography;
using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class WuxTests
{
    private const int ZERO = 0, KEY_LENGTH = 16, SECTOR = 32768, TABLE = 32, HEADER = 1024;
    private const int COUNT = 7, IMAGE_BYTES = COUNT * SECTOR, FIRST = 1, SECOND = 2, CLUSTER = 3;
    private const int STRIDE = 4, KEY_OFFSET = 447, BLOCK = SECTOR * SECOND, PAYLOAD = BLOCK - HEADER;
    private const int FORMAT_OFFSET = 8, LENGTH_OFFSET = 16, MAGIC = 0x30585557, HEADER_SIZE = 4;
    private const string FORMAT = "bink";
    private static readonly byte[] KEY = new byte[KEY_LENGTH];
    private static readonly WuxLayout LAYOUT = new(SECOND, CLUSTER, FORMAT);

    [TestMethod]
    public void ReconstructsAFileAcrossHashHeadersAndRemappedSectors()
    {
        using var aes = Aes.Create();
        aes.Key = KEY;
        var image = _Image(aes);
        using var stream = new MemoryStream(image);
        var disc = new WuxReader(stream, LAYOUT, KEY, KEY);
        byte[] expected = [FIRST, SECOND];
        CollectionAssert.AreEqual(expected, disc.Read(PAYLOAD - FIRST, SECOND));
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
        Array.ForEach(Enumerable.Range(ZERO, COUNT).ToArray(), index =>
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(TABLE + index * STRIDE), COUNT - FIRST - index));
        var ticket = new byte[SECTOR];
        _Encrypt(aes, KEY).CopyTo(ticket, KEY_OFFSET);
        _Encrypt(aes, ticket).CopyTo(bytes, (COUNT - SECOND) * SECTOR);
        var contents = new byte[PAYLOAD];
        contents[^FIRST] = FIRST;
        _WriteBlock(bytes, aes, CLUSTER, contents);
        contents[ZERO] = SECOND;
        _WriteBlock(bytes, aes, CLUSTER + SECOND, contents);
        return bytes;
    }

    private static void _WriteBlock(byte[] image, Aes aes, int sector, byte[] contents)
    {
        var data = new byte[BLOCK];
        _Encrypt(aes, new byte[HEADER]).CopyTo(data, ZERO);
        _Encrypt(aes, contents).CopyTo(data, HEADER);
        Array.Copy(data, ZERO, image, (COUNT - sector) * SECTOR, SECTOR);
        Array.Copy(data, SECTOR, image, (COUNT - sector - FIRST) * SECTOR, SECTOR);
    }

    private static byte[] _Encrypt(Aes aes, byte[] bytes) => aes.EncryptCbc(bytes, KEY, PaddingMode.None);
}
