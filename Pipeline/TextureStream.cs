namespace Boom.Pipeline;

public sealed class TextureStream(byte[] source)
{
    private const int SOURCE_START = 0, EMPTY_OUTPUT = 0, LITERAL_BIAS = 0;
    private const int MATCH = 64, CONTINUE = 128, MIN_MATCH = 3;
    private int _position;

    public byte[] Expand(int size)
    {
        var result = new byte[size];
        _position = SOURCE_START;
        var written = Enumerable.Range(0, source.Length)
            .TakeWhile(_ => _position < source.Length)
            .Aggregate(EMPTY_OUTPUT, (cursor, _) => _ExpandToken(result, cursor));
        if (written != size)
            throw new InvalidDataException("Incomplete texture stream.");

        return result;
    }

    private int _ExpandToken(byte[] result, int cursor)
    {
        var token = _Byte();
        var match = token % CONTINUE >= MATCH;
        var count = _Number(token, MATCH) + (match ? MIN_MATCH : LITERAL_BIAS);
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
        if (distance == 0 || distance > cursor)
            throw new InvalidDataException("Invalid texture back reference.");

        _Repeat(result, cursor, count, distance);
        return cursor + count;
    }

    private static void _Repeat(byte[] output, int cursor, int length, int distance)
    {
        var size = Math.Min(length, distance);
        Array.Copy(output, cursor - distance, output, cursor, size);
        if (length <= size)
            return;

        _Repeat(output, cursor + size, length - size, distance + size);
    }

    private int _Number(int token, int radix, int value = 0, int depth = 0)
    {
        const int MAX_TOKEN_VALUE = 4194432, MAX_TOKEN_DEPTH = 3;
        var next = value * CONTINUE + token % radix;
        if (next > MAX_TOKEN_VALUE || depth > MAX_TOKEN_DEPTH)
            throw new InvalidDataException("Invalid texture length.");

        return token < CONTINUE ? next : _Number(_Byte(), CONTINUE, next, depth + 1);
    }

    private byte _Byte()
    {
        if (_position >= source.Length)
            throw new InvalidDataException("Truncated texture stream.");

        return source[_position++];
    }
}
