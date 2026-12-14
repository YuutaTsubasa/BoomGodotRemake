using System.Buffers.Binary;
using System.Text.Json.Serialization;

namespace Boom.Pipeline;

[method: JsonConstructor]
public readonly record struct Crop(int X, int Y, int Width, int Height, bool Clockwise)
{
    public string Filter()
    {
        const string AREA = "crop={0}:{1}:{2}:{3},", TURN = "transpose=clock,";
        return string.Format(AREA, Width, Height, X, Y) + (Clockwise ? TURN : string.Empty);
    }

    public bool Fits(int width, int height)
    {
        const int ZERO = 0;
        return X >= ZERO && Y >= ZERO && Width > ZERO && Height > ZERO && X <= width - Width && Y <= height - Height;
    }
}

public static class TextureData
{
    public const int WIDTH = 512, HEIGHT = 256, SIDE = 1024;
    private const int DDS = 128, HEADER = 256, RGBA = 4, TILE = 8, AREA = TILE * TILE;
    private static readonly byte[] CTPK = "CTPK"u8.ToArray(), MAGIC = "DDS "u8.ToArray();

    public static byte[] Decode(byte[] bytes, bool disc)
    {
        if (!disc)
        {
            if (bytes.Length != HEADER + WIDTH * HEIGHT * RGBA || !bytes.AsSpan().StartsWith(CTPK))
                throw new InvalidDataException("Expected a 512x256 CTPK atlas.");

            return Untile(bytes[HEADER..], WIDTH);
        }

        var dds = new TextureStream(bytes).Expand(DDS + SIDE * SIDE * RGBA);
        if (!dds.AsSpan().StartsWith(MAGIC))
            throw new InvalidDataException("Expected a DDS atlas.");

        return dds[DDS..];
    }

    public static byte[] Untile(byte[] pixels, int width)
    {
        const int FIRST = 0, SECOND = 2;
        var result = new byte[pixels.Length];
        Array.ForEach(Enumerable.Range(FIRST, pixels.Length / RGBA).ToArray(), index =>
        {
            var x = index % width;
            var y = index / width;
            var tile = (y / TILE * (width / TILE) + x / TILE) * AREA;
            var source = tile + _Spread(x % TILE) + SECOND * _Spread(y % TILE);
            var color = BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(source * RGBA));
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(index * RGBA), color);
        });
        return result;
    }

    private static int _Spread(int x)
    {
        const int TWO = 2, FOUR = 4, SIXTEEN = 16;
        return x % TWO + x / TWO % TWO * FOUR + x / FOUR * SIXTEEN;
    }
}
