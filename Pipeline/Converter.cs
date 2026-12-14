using System.Diagnostics;

namespace Boom.Pipeline;

public static class Converter
{
    private const string ROMS = "__ROMs__", OUTPUT = "Game/Generated", SUFFIX = ".asset.json";
    private const string TEMP = "private", FFMPEG = "ffmpeg", DOT = ".";
    private const int SUCCESS = 0, EMPTY = 0;
    private static readonly string[] OPTIONS = ["-nostdin", "-v", "error", "-f", "moflex", "-i"];
    private static readonly string[] STILL = ["-frames:v", "1", "-an"];
    private static readonly string[] CLIP = ["-an", "-c:v", "libtheora", "-q:v", "7", "-pix_fmt", "yuv420p"];
    private static readonly string[] SOUND = ["-map", "0:a:0", "-vn", "-c:a", "libmp3lame"];

    public static void Build(string path)
    {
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
        var bytes = recipe.Read(rom);
        Directory.CreateDirectory(TEMP);
        Directory.CreateDirectory(OUTPUT);
        var input = Path.Combine(TEMP, Path.GetRandomFileName());
        var stage = input + DOT + recipe.Format;
        try
        {
            File.WriteAllBytes(input, bytes);
            _Transcode(recipe, input, stage);
            File.Move(stage, Path.Combine(OUTPUT, name), true);
            Console.WriteLine($"Built {name}.");
        }
        finally
        {
            File.Delete(input);
            File.Delete(stage);
        }
    }

    private static void _Transcode(Reference recipe, string input, string output)
    {
        const string SEEK = "-ss", TIME = "-t", FILTER = "-vf", SCALE = "scale=iw*{0}:ih*{0}:flags={1}";
        var filter = string.Format(SCALE, recipe.Factor, recipe.Scale);
        string[] media = recipe.Format switch
        {
            Reference.AUDIO => SOUND,
            Reference.IMAGE => [FILTER, filter, .. STILL],
            _ => [FILTER, filter, .. CLIP]
        };
        var info = new ProcessStartInfo(FFMPEG) { UseShellExecute = false, CreateNoWindow = true };
        string[] args = [.. OPTIONS, input, SEEK, recipe.StartSeconds.ToString(),
            TIME, recipe.DurationSeconds.ToString(), .. media, output];
        Array.ForEach(args, info.ArgumentList.Add);
        using var process = Process.Start(info) ?? throw new IOException("Cannot start FFmpeg.");
        process.WaitForExit();
        if (process.ExitCode != SUCCESS || new FileInfo(output).Length == EMPTY)
            throw new InvalidDataException("FFmpeg could not produce the requested media.");
    }
}
