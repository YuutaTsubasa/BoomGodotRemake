using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Boom.Pipeline;

internal sealed class CrystalSection(ReadOnlyMemory<byte> data)
{
    public ReadOnlyMemory<byte> Data { get; } = data;
    private const int SECTION_START = 0, TAG_BYTES = 4, LENGTH_BYTES = sizeof(int), HEADER_BYTES = TAG_BYTES + LENGTH_BYTES;
    private const int BYTE_SIZE = sizeof(byte), SHORT_BYTES = sizeof(ushort), ID_BYTES = sizeof(uint);
    private const int COUNT_BYTES = sizeof(int), COMPONENT_BYTES = sizeof(float);
    private const byte NAME_TERMINATOR = 0;

    public CrystalSection Slice(int start, int length)
    {
        if (int.IsNegative(start) || int.IsNegative(length) || start > Data.Length - length)
            throw new InvalidDataException("SC section exceeds its container.");

        return new(Data.Slice(start, length));
    }

    public byte Byte(int p) => Slice(p, BYTE_SIZE).Data.Span[SECTION_START];
    public ushort Short(int p) => BinaryPrimitives.ReadUInt16LittleEndian(Slice(p, SHORT_BYTES).Data.Span);
    public uint Id(int p) => BinaryPrimitives.ReadUInt32LittleEndian(Slice(p, ID_BYTES).Data.Span);
    public int Count(int p) => BinaryPrimitives.ReadInt32LittleEndian(Slice(p, COUNT_BYTES).Data.Span);

    public float Number(int p)
    {
        var value = BinaryPrimitives.ReadSingleLittleEndian(Slice(p, COMPONENT_BYTES).Data.Span);
        return float.IsFinite(value) ? value : throw new InvalidDataException("Nonfinite SC component.");
    }

    public Vector3 Vector(int offset)
    {
        const int Y_OFFSET = COMPONENT_BYTES, Z_OFFSET = Y_OFFSET + COMPONENT_BYTES;
        return new(Number(offset), Number(offset + Y_OFFSET), Number(offset + Z_OFFSET));
    }

    public string Name(int p, int length)
    {
        var field = Slice(p, length).Data.Span;
        var end = field.IndexOf(NAME_TERMINATOR);
        return Encoding.ASCII.GetString(int.IsNegative(end) ? field : field[..end]);
    }

    public CrystalSection Single(string tag) => Children(tag).ToArray() is [var section] ? section
        : throw new InvalidDataException($"Expected one SC {tag} section.");

    public IEnumerable<CrystalSection> Children(string tag)
    {
        var cursor = SECTION_START;
        return Enumerable.Range(SECTION_START, Data.Length).TakeWhile(_ => cursor < Data.Length).Select(_ =>
        {
            var start = cursor;
            var length = Count(start + TAG_BYTES);
            if (length < LENGTH_BYTES)
                throw new InvalidDataException("Invalid SC chunk length.");

            var payload = Slice(start + HEADER_BYTES, length - LENGTH_BYTES);
            cursor = start + TAG_BYTES + length;
            return (Tag: Name(start, TAG_BYTES), Payload: payload);
        }).Where(pair => pair.Tag == tag).Select(pair => pair.Payload).ToArray();
    }
}
