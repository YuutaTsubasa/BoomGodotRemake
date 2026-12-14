using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Pipeline;

public sealed class MediaCache(string stamp, string output)
{
    private const string VERSION = "1";

    public bool Matches(Reference recipe) =>
        File.Exists(stamp) && File.Exists(output) && File.ReadAllText(stamp) == _Digest(recipe);

    public void Record(Reference recipe) => File.WriteAllText(stamp, _Digest(recipe));

    private string _Digest(Reference recipe)
    {
        using var file = File.OpenRead(output);
        var settings = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(recipe));
        return VERSION + Convert.ToHexString(settings) + Convert.ToHexString(SHA256.HashData(file));
    }
}
