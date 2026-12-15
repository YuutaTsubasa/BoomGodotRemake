using System.Text.Json;

namespace Boom.Core;

public sealed class Saves(string directory)
{
    [method: System.Text.Json.Serialization.JsonConstructor]
    private readonly record struct Snapshot(int Version, SaveKey Key, Run Run);
    private const int VERSION = 2, LEGACY = 1;
    private const string NAME = "{0}-{1}.json", STAGING = ".tmp";
    private static readonly JsonSerializerOptions OPTIONS = new() { RespectRequiredConstructorParameters = true };

    public string PathFor(SaveKey key) => Path.Combine(directory, string.Format(NAME, key.Game, key.Slot));

    public void Archive(SaveKey key)
    {
        const string BACKUP = ".deleted";
        var path = PathFor(key);
        File.Move(path, path + BACKUP, true);
    }

    public Run? Read(SaveKey key)
    {
        var path = PathFor(key);
        if (!File.Exists(path))
            return null;

        try
        {
            var data = JsonSerializer.Deserialize<Snapshot>(File.ReadAllBytes(path), OPTIONS);
            if (data.Version == LEGACY && data.Key == key)
                return _Migrate(data.Run, path);

            if (data.Version != VERSION || data.Key != key || !data.Run.Valid)
                throw new InvalidDataException("Unknown or damaged save.");

            return data.Run;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Cannot parse save.", error);
        }
    }

    private static Run _Migrate(Run run, string path)
    {
        const int TOTAL = 12, END = 1950, JUMP = 14, ZERO = 0, MAX = 200;
        const string BACKUP = ".v1";
        if (run.X is < ZERO or > END || run.Rings is < ZERO or > TOTAL || run.Height is < ZERO or > MAX
            || run.Velocity is < -JUMP or > JUMP)
            throw new InvalidDataException("Invalid legacy course.");

        if (!File.Exists(path + BACKUP))
            File.Copy(path, path + BACKUP);

        return Run.NEW;
    }

    public void Write(SaveKey key, Run run)
    {
        if (!run.Valid)
            throw new InvalidDataException("Invalid run state.");

        Directory.CreateDirectory(directory);
        var path = PathFor(key);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Snapshot(VERSION, key, run));
        File.WriteAllBytes(path + STAGING, bytes);
        File.Move(path + STAGING, path, true);
    }
}
