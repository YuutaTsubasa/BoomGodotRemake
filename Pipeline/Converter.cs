using System.Diagnostics;

namespace Boom.Pipeline;

public static class Converter
{
    private const string ROMS = "__ROMs__", OUTPUT = "Game/Generated", SUFFIX = ".asset.json";
    private const string TEMP = "private", FFMPEG = "ffmpeg", DOT = ".";
    private const string MOBIPEG = ".tools/mobipeg/ffmpeg.exe", DISC = ".disckey", COMMON = "wiiu-common.key";
    private const string TGA = ".tga", BINK = ".bk2";
    private const int SUCCESS = 0, EMPTY = 0;
    private static readonly string[] OPTIONS = ["-nostdin", "-v", "error"];
    private static readonly string[] MOVIE = ["-f", "moflex", "-i"], FILE = ["-i"];
    private static readonly string[] HANDHELD = ["-f", "rawvideo", "-pix_fmt", "rgba", "-s", "512x256", "-i"];
    private static readonly string[] CONSOLE = ["-f", "rawvideo", "-pix_fmt", "bgra", "-s", "1024x1024", "-i"];
    private static readonly string[] STILL = ["-frames:v", "1", "-an"];
    private static readonly string[] CLIP = ["-an", "-c:v", "libtheora", "-q:v", "7", "-pix_fmt", "yuv420p"];
    private static readonly string[] SOUND = ["-map", "0:a:0", "-vn", "-c:a", "libmp3lame"];

    public static void Build(string path)
    {
        const string STAMP = ".digest";
        var recipe = Reference.Load(path);
        recipe.Validate();
        var name = Path.GetFileName(path)[..^SUFFIX.Length];
        if (!name.EndsWith(DOT + recipe.Format, StringComparison.Ordinal))
            throw new InvalidDataException($"Output extension mismatch in {path}.");

        var source = Path.Combine(ROMS, recipe.Source);
        if (!File.Exists(source))
        {
            Console.WriteLine($"Skipping {name} (source absent).");
            return;
        }

        using var rom = File.OpenRead(source);
        var disc = recipe.Wux is { } layout ? _OpenDisc(rom, layout, source) : null;
        var bytes = recipe.Read(rom, disc);
        var output = Path.Combine(OUTPUT, name);
        var cache = new MediaCache(Path.Combine(TEMP, name + STAMP), output);
        if (cache.Matches(recipe))
        {
            Console.WriteLine($"Reusing {name}.");
            return;
        }

        _Convert(recipe, bytes, output);
        cache.Record(recipe);
        Console.WriteLine($"Built {name}.");
    }

    private static void _Convert(Reference recipe, byte[] bytes, string output)
    {
        var suffix = recipe.Wux?.Encoding switch
        {
            WuxLayout.BINK => BINK,
            WuxLayout.TGA => TGA,
            _ => string.Empty
        };
        Directory.CreateDirectory(TEMP);
        Directory.CreateDirectory(OUTPUT);
        var input = Path.Combine(TEMP, Path.GetRandomFileName() + suffix);
        var stage = input + DOT + recipe.Format;
        try
        {
            var data = recipe.Crop.HasValue ? TextureData.Decode(bytes, recipe.Wux.HasValue) : bytes;
            File.WriteAllBytes(input, data);
            _Transcode(recipe, input, stage);
            File.Move(stage, output, true);
        }
        finally
        {
            File.Delete(input);
            File.Delete(stage);
        }
    }

    private static WuxReader _OpenDisc(Stream rom, WuxLayout layout, string path)
    {
        var key = Path.ChangeExtension(path, DISC);
        var common = Path.Combine(ROMS, COMMON);
        if (!File.Exists(key) || !File.Exists(common))
            throw new InvalidDataException("WUX requires local disc and common keys. See README or use -NoMedia.");

        return new WuxReader(rom, layout, File.ReadAllBytes(key), File.ReadAllBytes(common));
    }

    private static void _Transcode(Reference recipe, string input, string output)
    {
        const string SEEK = "-ss", TIME = "-t", FILTER = "-vf", SCALE = "scale=iw*{0}:ih*{0}:flags={1}";
        var filter = recipe.Crop?.Filter() + string.Format(SCALE, recipe.Factor, recipe.Scale);
        string[] media = recipe.Format switch
        {
            Reference.AUDIO => SOUND,
            Reference.IMAGE => [FILTER, filter, .. STILL],
            _ => [FILTER, filter, .. CLIP]
        };
        var tool = recipe.Wux?.Encoding == WuxLayout.BINK ? MOBIPEG : FFMPEG;
        if (tool == MOBIPEG && !File.Exists(tool))
            throw new FileNotFoundException("Install mobipeg under .tools/mobipeg as described in README.");

        var info = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true };
        var demux = (recipe.Crop.HasValue, recipe.Wux.HasValue) switch
        {
            (true, true) => CONSOLE,
            (true, false) => HANDHELD,
            (false, true) => FILE,
            _ => MOVIE
        };
        string[] args = [.. OPTIONS, .. demux, input, SEEK, recipe.StartSeconds.ToString(),
            TIME, recipe.DurationSeconds.ToString(), .. media, output];
        Array.ForEach(args, info.ArgumentList.Add);
        using var process = Process.Start(info) ?? throw new IOException("Cannot start FFmpeg.");
        process.WaitForExit();
        if (process.ExitCode != SUCCESS || new FileInfo(output).Length == EMPTY)
            throw new InvalidDataException("FFmpeg could not produce the requested media.");
    }
}
