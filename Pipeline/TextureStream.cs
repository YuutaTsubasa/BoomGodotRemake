namespace Boom.Pipeline;

public sealed class TextureStream(byte[] source)
{
    private const int FIRST = 0, MATCH = 64, CONTINUE = 128, MIN_MATCH = 3;
    private int _position;

    public byte[] Expand(int size)
    {
        var result = new byte[size];
        _position = FIRST;
        var written = Enumerable.Range(FIRST, source.Length)
            .TakeWhile(_ => _position < source.Length)
            .Aggregate(FIRST, (cursor, _) => _ExpandToken(result, cursor));
        if (written != size)
            throw new InvalidDataException("Incomplete texture stream.");

        return result;
    }

    private int _ExpandToken(byte[] result, int cursor)
    {
        var token = _Byte();
        var match = token % CONTINUE >= MATCH;
        var count = _Number(token, MATCH) + (match ? MIN_MATCH : FIRST);
        if (count > result.Length - cursor)
            throw new InvalidDataException("Texture stream exceeds output size.");

        if (!match)
        {
            if (count > source.Length - _position)
                throw new InvalidDataException("Truncated literal.");

            source.AsSpan(_position, count).CopyTo(result.AsSpan(cursor));
            _position += count;
            return cursor + count;
        }

        var distance = _Number(_Byte(), CONTINUE);
        if (distance == FIRST || distance > cursor)
            throw new InvalidDataException("Invalid texture back reference.");

        _Repeat(result, cursor, count, distance);
        return cursor + count;
    }

    private static void _Repeat(byte[] output, int cursor, int length, int distance)
    {
        const int DOUBLE = 2;
        var size = Math.Min(length, distance);
        Array.Copy(output, cursor - distance, output, cursor, size);
        if (length <= size)
            return;

        _Repeat(output, cursor + size, length - size, distance * DOUBLE);
    }

    private int _Number(int token, int radix, int value = FIRST, int depth = FIRST)
    {
        const int MAX = 4194432, LIMIT = 3, STEP = 1;
        var next = value * CONTINUE + token % radix;
        if (next > MAX || depth > LIMIT)
            throw new InvalidDataException("Invalid texture length.");

        return token < CONTINUE ? next : _Number(_Byte(), CONTINUE, next, depth + STEP);
    }

    private byte _Byte()
    {
        if (_position >= source.Length)
            throw new InvalidDataException("Truncated texture stream.");

        return source[_position++];
    }
}
