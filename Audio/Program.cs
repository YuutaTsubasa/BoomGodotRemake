using System.Diagnostics;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Handheld;
using Boom.Remake.Assets.WiiU;

const string BANKS = "banks", DISC = ".wux", DISC_KEY = ".disckey", COMMON = "__ROMs__/wiiu-common.key";
if (args is not [var recipe, var image, var destination])
    throw new ArgumentException("Expected an audio reference, local image and output directory.");

using var document = JsonDocument.Parse(File.ReadAllBytes(recipe));
var banks = document.RootElement.GetProperty(BANKS).EnumerateObject().ToArray();
Directory.CreateDirectory(destination);
if (image.EndsWith(DISC, StringComparison.OrdinalIgnoreCase))
{
    using var volume = new WuxStream(image);
    using var reader = WudGame.Open(volume, File.ReadAllBytes(Path.ChangeExtension(image, DISC_KEY)), File.ReadAllBytes(COMMON));
    Array.ForEach(banks, bank => ExportDisc(reader, bank));
    return;
}

using var card = new CardAssetReader(image);
Array.ForEach(banks, bank =>
{
    using var data = new MemoryStream();
    card.CopyTo(bank.Name, data);
    var samples = new Fsb5DspBank(data.ToArray());
    Array.ForEach(bank.Value.EnumerateObject().ToArray(), cue =>
    {
        var wave = samples.ReadSample(cue.Value.GetString()!);
        using var output = File.Create(Output(cue));
        PcmWaveWriter.Write(output, wave.SampleRate, wave.Channels, wave.Samples);
    });
});

string Output(JsonProperty cue)
{
    const string WAV = ".wav";
    if (!cue.Name.All(char.IsAsciiLetter))
        throw new InvalidDataException($"Invalid sound name {cue.Name}.");

    return Path.Combine(destination, cue.Name + WAV);
}

void ExportDisc(WudFileReader reader, JsonProperty bank)
{
    var sheet = new AcbCueSheet(reader.Read(bank.Name));
    var data = sheet.EmbeddedBank;
    using var stream = new MemoryStream(data.ToArray());
    var index = Afs2Bank.Read(stream);
    Array.ForEach(bank.Value.EnumerateObject().ToArray(), cue =>
    {
        var waves = sheet.Waves(cue.Value.GetString()!);
        if (waves.Count == 0 || waves[0].Streamed)
            throw new InvalidDataException($"Expected an embedded sound for {cue.Name}.");

        var track = index.Find(checked((uint)waves[0].Id));
        DiscSound.Decode(data.Span.Slice((int)track.Offset, (int)track.Length), Output(cue));
    });
}

internal static class DiscSound
{
    private static readonly byte[] MAGIC = "HCA"u8.ToArray();
    private static readonly string[] OPTIONS = ["-nostdin", "-v", "error", "-y", "-f"];
    private static readonly string[] PCM = ["-i", "pipe:0", "-c:a", "pcm_s16le"];

    public static void Decode(ReadOnlySpan<byte> data, string output)
    {
        const string FFMPEG = "ffmpeg", ADX = "adx", HCA = "hca";
        const int SUCCESS = 0;
        var format = data.StartsWith(MAGIC) ? HCA : ADX;
        var info = new ProcessStartInfo(FFMPEG) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
        string[] args = [.. OPTIONS, format, .. PCM, output];
        Array.ForEach(args, info.ArgumentList.Add);
        using var process = Process.Start(info) ?? throw new IOException("Cannot start FFmpeg.");
        process.StandardInput.BaseStream.Write(data);
        process.StandardInput.Close();
        process.WaitForExit();
        if (process.ExitCode != SUCCESS)
            throw new InvalidDataException($"Cannot decode sound {output}.");
    }
}
