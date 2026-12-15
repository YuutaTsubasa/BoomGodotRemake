using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Boom.Pipeline;

internal sealed class CrystalSection(ReadOnlyMemory<byte> data)
{
    public ReadOnlyMemory<byte> Data { get; } = data;
    private const int ZERO = 0, ONE = 1, SHORT = sizeof(ushort), WORD = 4, HEADER = 8;
    private const byte END = 0;

    public CrystalSection Slice(int start, int length)
    {
        if (start < ZERO || length < ZERO || start > Data.Length - length)
            throw new InvalidDataException("SC section exceeds its container.");

        return new(Data.Slice(start, length));
    }

    public byte Byte(int p) => Slice(p, ONE).Data.Span[ZERO];
    public ushort Short(int p) => BinaryPrimitives.ReadUInt16LittleEndian(Slice(p, SHORT).Data.Span);
    public uint Id(int p) => BinaryPrimitives.ReadUInt32LittleEndian(Slice(p, WORD).Data.Span);
    public int Count(int p) => BinaryPrimitives.ReadInt32LittleEndian(Slice(p, WORD).Data.Span);

    public float Number(int p)
    {
        var value = BinaryPrimitives.ReadSingleLittleEndian(Slice(p, WORD).Data.Span);
        return float.IsFinite(value) ? value : throw new InvalidDataException("Nonfinite SC component.");
    }

    public Vector3 Vector(int p) => new(Number(p), Number(p + WORD), Number(p + HEADER));

    public string Name(int p, int length)
    {
        var field = Slice(p, length).Data.Span;
        var end = field.IndexOf(END);
        return Encoding.ASCII.GetString(end < ZERO ? field : field[..end]);
    }

    public CrystalSection Single(string tag) => Children(tag).ToArray() is [var section] ? section
        : throw new InvalidDataException($"Expected one SC {tag} section.");

    public IEnumerable<CrystalSection> Children(string tag)
    {
        var cursor = ZERO;
        return Enumerable.Range(ZERO, Data.Length / HEADER + ONE).TakeWhile(_ => cursor < Data.Length).Select(_ =>
        {
            var start = cursor;
            var length = Count(start + WORD);
            if (length < WORD)
                throw new InvalidDataException("Invalid SC chunk length.");

            var payload = Slice(start + HEADER, length - WORD);
            cursor = start + WORD + length;
            return (Tag: Name(start, WORD), Payload: payload);
        }).Where(pair => pair.Tag == tag).Select(pair => pair.Payload).ToArray();
    }
}
