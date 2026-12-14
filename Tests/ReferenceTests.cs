using System.Security.Cryptography;
using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class ReferenceTests
{
    private const string FILE = "sample.cci", FORMAT = "ogv", SCALE = "lanczos";
    private const int START = 1, LENGTH = 3, FIRST_SECOND = 0, DURATION = 8, FACTOR = 2;
    private static readonly byte[] SOURCE = [9, 2, 3, 4, 8], EXPECTED = [2, 3, 4];
    private static readonly Reference SAMPLE = new(FILE, START, LENGTH,
        Convert.ToHexString(SHA256.HashData(EXPECTED)), FORMAT, SCALE, FACTOR, FIRST_SECOND, DURATION);

    [TestMethod]
    public void ReadsOnlyTheVerifiedSlice()
    {
        using var input = new MemoryStream(SOURCE);
        CollectionAssert.AreEqual(EXPECTED, SAMPLE.Read(input));
    }

    [TestMethod]
    public void RejectsWrongEditionAndTruncation()
    {
        using var input = new MemoryStream(EXPECTED);
        Assert.ThrowsExactly<InvalidDataException>(() => SAMPLE.Read(input));
        using var wrong = new MemoryStream(new byte[SOURCE.Length]);
        Assert.ThrowsExactly<InvalidDataException>(() => SAMPLE.Read(wrong));
    }

    [TestMethod]
    [DataRow("../other.cci", "png", "neighbor")]
    [DataRow("C:\\other.cci", "mp3", "neighbor")]
    [DataRow("sample.cci", "exe", "lanczos")]
    [DataRow("sample.cci", "ogv", "unknown")]
    public void RejectsUnsafeOrUnsupportedRecipes(string source, string format, string scale)
    {
        var invalid = SAMPLE with { Source = source, Format = format, Scale = scale };
        Assert.ThrowsExactly<InvalidDataException>(() => invalid.Validate());
    }

    [TestMethod]
    public void CacheRequiresIntactOutputAndMatchingSettings()
    {
        const string NAME = "example.ogv", STAMP = "example.digest";
        var folder = Directory.CreateTempSubdirectory().FullName;
        var output = Path.Combine(folder, NAME);
        var stamp = Path.Combine(folder, STAMP);
        var cache = new MediaCache(stamp, output);
        Assert.IsFalse(cache.Matches(SAMPLE));
        File.WriteAllBytes(output, EXPECTED);
        Assert.IsFalse(cache.Matches(SAMPLE));
        cache.Record(SAMPLE);
        Assert.IsTrue(cache.Matches(SAMPLE));
        Assert.IsFalse(cache.Matches(SAMPLE with { StartSeconds = DURATION }));
        File.WriteAllBytes(output, SOURCE);
        Assert.IsFalse(cache.Matches(SAMPLE));
        File.Delete(output);
        Assert.IsFalse(cache.Matches(SAMPLE));
        File.Delete(stamp);
        Directory.Delete(folder);
    }

    [TestMethod]
    public void ParsesCheckedInRecipes()
    {
        const string PATH = "../../../../Assets", PATTERN = "*.asset.json";
        var folder = Path.Combine(AppContext.BaseDirectory, PATH);
        var recipes = Directory.GetFiles(folder, PATTERN);
        Assert.IsNotEmpty(recipes);
        Array.ForEach(recipes, file => Reference.Load(file).Validate());
    }
}
