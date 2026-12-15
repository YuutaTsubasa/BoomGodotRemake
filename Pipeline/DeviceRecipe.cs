using System.Text.Json;
using System.Text.RegularExpressions;
using Boom.Core;

namespace Boom.Pipeline;

public readonly record struct DeviceRecipe(string Source, string MotionNode, string? Output,
    string? Geometry, Dictionary<string, string>? Textures, string? Game = null,
    string[]? StaticParts = null, string[]? MovingParts = null, bool SpinUp = false)
{
    private const string ARCHIVE = @"\A/(?:[A-Za-z0-9_-]+/)+[A-Za-z0-9_-]+\.asan\.cooked\z";
    private const string MESH = @"\A[A-Za-z0-9_-]+\z", TEXTURE = @"\A[A-Za-z0-9_-]+\.tga\z";
    private const string GLB = ".glb", PNG = ".png", SUFFIX = ".asset.json";
    private const char ROOT = '/';

    public static DeviceRecipe Load(string path)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var recipe = JsonSerializer.Deserialize<DeviceRecipe>(File.ReadAllBytes(path), options);
        var output = recipe.Output ?? recipe.Source;
        if (output is not (DeviceMotion.ANCHOR or DeviceMotion.FAN) || Path.GetFileName(path) != output + SUFFIX ||
            string.IsNullOrWhiteSpace(recipe.MotionNode) || !recipe._ValidSource())
            throw new InvalidDataException($"Invalid device reference {path}.");

        return recipe;
    }

    private bool _ValidSource()
    {
        if (Output == null)
            return Geometry == null && Textures == null && StaticParts == null && MovingParts == null;

        var validParts = (StaticParts == null || StaticParts.All(p => Regex.IsMatch(p ?? string.Empty, MESH)))
            && (MovingParts == null || MovingParts.All(p => Regex.IsMatch(p ?? string.Empty, MESH)));
        return validParts && Regex.IsMatch(Source ?? string.Empty, ARCHIVE) && Regex.IsMatch(Geometry ?? string.Empty, MESH)
            && Textures != null && Textures.All(entry => DeviceAsset.IsLocalPng(entry.Key)
                && Regex.IsMatch(entry.Value ?? string.Empty, TEXTURE));
    }

    public byte[]? Read(string folder)
    {
        if (Output != null)
        {
            var directory = Path.Combine(folder, Source.TrimStart(ROOT));
            var model = Path.Combine(directory, Geometry + GLB);
            if (File.Exists(model))
                return _Pack(model, directory, Textures);
        }

        var legacy = Path.Combine(folder, Output ?? Source);
        return File.Exists(legacy) ? _Pack(legacy, folder, null) : null;
    }

    private byte[]? _Pack(string model, string directory, Dictionary<string, string>? textures)
    {
        byte[] ReadImage(string name)
        {
            var file = textures != null && textures.TryGetValue(name, out var texture)
                ? Path.ChangeExtension(texture, PNG) : name;
            return File.ReadAllBytes(Path.Combine(directory, file));
        }

        try
        {
            return DeviceAsset.Pack(File.ReadAllBytes(model), MotionNode, ReadImage);
        }
        catch (FileNotFoundException missing)
        {
            Console.WriteLine($"Skipping {model}. Missing {missing.FileName}.");
            return null;
        }
    }
}
