using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Boom.Pipeline;

public readonly record struct Reference(string Source, long Offset, int Length, string Sha256,
    string Format, string Scale, int Factor, int StartSeconds, int DurationSeconds)
{
    public const string VIDEO = "ogv", IMAGE = "png", AUDIO = "mp3";
    private const int MIN = 1, ZERO = 0, MAX_BYTES = 128 * 1024 * 1024, MAX_SCALE = 4, MAX_TIME = 300;
    private const string FILE = @"^[\w &(),.-]+\.cci\z", HASH = @"^[a-fA-F0-9]{64}\z";
    private const string SMOOTH = "lanczos", PIXEL = "neighbor";
    private static readonly JsonSerializerOptions OPTIONS = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    public static Reference Load(string path) => JsonSerializer.Deserialize<Reference>(File.ReadAllText(path), OPTIONS);

    public void Validate()
    {
        if (Source is null || !Regex.IsMatch(Source, FILE) || Sha256 is null || !Regex.IsMatch(Sha256, HASH))
            throw new InvalidDataException("Expected a local CCI filename and SHA-256 digest.");

        if (Offset < ZERO || Length is < MIN or > MAX_BYTES || Format is not (VIDEO or IMAGE or AUDIO))
            throw new InvalidDataException("Unsupported format or byte range.");

        if (Scale is not (SMOOTH or PIXEL) || Factor is < MIN or > MAX_SCALE ||
            StartSeconds is < ZERO or > MAX_TIME || DurationSeconds is < MIN or > MAX_TIME)
            throw new InvalidDataException("Invalid filter or time range.");
    }

    public byte[] Read(Stream rom)
    {
        Validate();
        if (Offset > rom.Length - Length)
            throw new InvalidDataException("Reference exceeds the image size.");

        rom.Position = Offset;
        var bytes = new byte[Length];
        rom.ReadExactly(bytes);
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(Convert.FromHexString(Sha256)))
            throw new InvalidDataException("Unexpected source bytes. Check the game edition.");

        return bytes;
    }
}
